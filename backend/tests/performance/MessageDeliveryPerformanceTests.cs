using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Taproom.Models;
using Taproom.Models.DTOs;
using Taproom.Repositories;
using Taproom.Services;
using Testcontainers.Redis;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using Xunit;
using Xunit.Abstractions;

namespace Taproom.Tests.Performance;

/// <summary>
/// Performance tests for message delivery validating the &lt;500ms requirement.
/// Uses TestContainers for realistic Redis testing and Stopwatch for accurate timing.
/// </summary>
public class MessageDeliveryPerformanceTests : IClassFixture<RedisPerformanceFixture>, IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly RedisPerformanceFixture _redisFixture;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly IServiceScope _scope;
    private readonly IMessageService _messageService;
    private readonly IUserSessionService _sessionService;
    private readonly IChannelService _channelService;

    private const string TestChannelId = "perf-test-channel";
    private const string TestUserId = "perf-test-user";
    private const string TestNickname = "PerfTestUser";
    private const string TestContent = "Performance test message content";
    private const int MaxLatencyMs = 500;

    public MessageDeliveryPerformanceTests(RedisPerformanceFixture redisFixture, ITestOutputHelper output)
    {
        _output = output;
        _redisFixture = redisFixture;

        // Create test application with Redis container
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    // Override Redis connection string to use test container
                    services.Configure<RedisPerformanceConnectionOptions>(options =>
                    {
                        options.ConnectionString = _redisFixture.ConnectionString;
                    });
                });
            });

        _client = _factory.CreateClient();
        _scope = _factory.Services.CreateScope();
        _messageService = _scope.ServiceProvider.GetRequiredService<IMessageService>();
        _sessionService = _scope.ServiceProvider.GetRequiredService<IUserSessionService>();
        _channelService = _scope.ServiceProvider.GetRequiredService<IChannelService>();
    }

    #region End-to-End Message Delivery Performance Tests

    [Fact]
    public async Task MessageDelivery_EndToEnd_CompletesWithin500ms()
    {
        // Arrange
        await SetupTestEnvironment();
        var stopwatch = Stopwatch.StartNew();
        var latencies = new List<long>();

        // Act & Assert
        for (int i = 0; i < 100; i++)
        {
            stopwatch.Restart();

            var messageResult = await _messageService.SendMessageAsync(
                TestChannelId,
                TestUserId,
                TestNickname,
                $"{TestContent} {i}");

            stopwatch.Stop();
            latencies.Add(stopwatch.ElapsedMilliseconds);

            Assert.True(stopwatch.ElapsedMilliseconds < MaxLatencyMs,
                $"Message delivery took {stopwatch.ElapsedMilliseconds}ms, exceeding {MaxLatencyMs}ms limit");
            Assert.False(messageResult.IsError);
            Assert.NotNull(messageResult.Value);
            Assert.NotEmpty(messageResult.Value.Id);
        }

        // Log statistics
        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var p95Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.95)).First();

        _output.WriteLine($"End-to-End Message Delivery Performance (100 messages):");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");

        Assert.True(avgLatency < MaxLatencyMs, $"Average latency {avgLatency:F2}ms exceeds {MaxLatencyMs}ms");
        Assert.True(p95Latency < MaxLatencyMs, $"95th percentile latency {p95Latency}ms exceeds {MaxLatencyMs}ms");
    }

    [Fact]
    public async Task MessageDelivery_EndToEndWithSSE_CompletesWithin500ms()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();

        var deliveryTimes = new ConcurrentBag<long>();
        var messagesReceived = new ConcurrentBag<string>();
        var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Start SSE stream listener
        var sseTask = Task.Run(async () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/channel/{TestChannelId}");
            request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationTokenSource.Token);
            using var stream = await response.Content.ReadAsStreamAsync(cancellationTokenSource.Token);
            using var reader = new StreamReader(stream);

            while (!cancellationTokenSource.Token.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;

                if (line.StartsWith("data: "))
                {
                    try
                    {
                        var jsonData = line.Substring(6);
                        var sseEvent = JsonSerializer.Deserialize<SSEEventData>(jsonData);

                        if (sseEvent?.Method == "newMessage" && sseEvent.Params != null)
                        {
                            var messageData = JsonSerializer.Deserialize<MessageResponse>(
                                ((JsonElement)sseEvent.Params).GetRawText());

                            if (messageData?.Content.StartsWith("EndToEndSSE") == true)
                            {
                                var timestamp = ExtractTimestampFromContent(messageData.Content);
                                var deliveryTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - timestamp;
                                deliveryTimes.Add(deliveryTime);
                                messagesReceived.Add(messageData.Id);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _output.WriteLine($"Error parsing SSE data: {ex.Message}");
                    }
                }
            }
        });

        // Wait for SSE connection to be established
        await Task.Delay(1000);

        // Send test messages with timestamps
        const int messageCount = 50;
        var sentMessages = new List<string>();

        for (int i = 0; i < messageCount; i++)
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var content = $"EndToEndSSE message {i} timestamp:{timestamp}";

            var messageResult = await _messageService.SendMessageAsync(
                TestChannelId, TestUserId, TestNickname, content);

            Assert.False(messageResult.IsError);
            sentMessages.Add(messageResult.Value.Id);
            await Task.Delay(100); // Space out messages
        }

        // Wait for all messages to be received
        var timeout = DateTime.UtcNow.AddSeconds(10);
        while (messagesReceived.Count < messageCount && DateTime.UtcNow < timeout)
        {
            await Task.Delay(100);
        }

        cancellationTokenSource.Cancel();

        try
        {
            await sseTask;
        }
        catch (OperationCanceledException)
        {
            // Expected when cancelling
        }

        // Assert delivery performance
        Assert.True(messagesReceived.Count >= messageCount * 0.9, // Allow 10% message loss for SSE
            $"Only received {messagesReceived.Count} out of {messageCount} messages");

        var deliveryTimesArray = deliveryTimes.ToArray();
        if (deliveryTimesArray.Length > 0)
        {
            var avgDeliveryTime = deliveryTimesArray.Average();
            var maxDeliveryTime = deliveryTimesArray.Max();
            var p95DeliveryTime = deliveryTimesArray.OrderBy(x => x).Skip((int)(deliveryTimesArray.Length * 0.95)).FirstOrDefault();

            _output.WriteLine($"End-to-End SSE Delivery Performance ({deliveryTimesArray.Length} messages):");
            _output.WriteLine($"  Average delivery time: {avgDeliveryTime:F2}ms");
            _output.WriteLine($"  Maximum delivery time: {maxDeliveryTime}ms");
            _output.WriteLine($"  95th percentile: {p95DeliveryTime}ms");

            Assert.True(avgDeliveryTime < MaxLatencyMs, $"Average SSE delivery time {avgDeliveryTime:F2}ms exceeds {MaxLatencyMs}ms");
            Assert.True(p95DeliveryTime < MaxLatencyMs, $"95th percentile SSE delivery time {p95DeliveryTime}ms exceeds {MaxLatencyMs}ms");
        }
    }

    #endregion

    #region SSE Delivery Latency Tests

    [Fact]
    public async Task SSE_ConnectionEstablishment_CompletesWithin500ms()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();
        var stopwatch = Stopwatch.StartNew();

        // Act
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/channel/{TestChannelId}");
        request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

        stopwatch.Stop();

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.True(stopwatch.ElapsedMilliseconds < MaxLatencyMs,
            $"SSE connection took {stopwatch.ElapsedMilliseconds}ms, exceeding {MaxLatencyMs}ms limit");

        _output.WriteLine($"SSE connection established in {stopwatch.ElapsedMilliseconds}ms");
    }

    #endregion

    #region Redis Operations Performance Tests

    [Fact]
    public async Task Redis_MessageStorage_CompletesWithin100ms()
    {
        // Arrange
        await SetupTestEnvironment();
        var messageRepository = _scope.ServiceProvider.GetRequiredService<IMessageRepository>();
        var latencies = new List<long>();

        // Act & Assert
        for (int i = 0; i < 100; i++)
        {
            var message = new Message
            {
                ChannelId = TestChannelId,
                UserId = TestUserId,
                Nickname = TestNickname,
                Content = $"Redis perf test {i}",
                Type = MessageType.User,
                Timestamp = DateTime.UtcNow
            };

            var stopwatch = Stopwatch.StartNew();
            var messageId = await messageRepository.AddMessageAsync(message);
            stopwatch.Stop();

            latencies.Add(stopwatch.ElapsedMilliseconds);

            Assert.True(stopwatch.ElapsedMilliseconds < 100,
                $"Redis message storage took {stopwatch.ElapsedMilliseconds}ms, exceeding 100ms limit");
            Assert.NotEmpty(messageId);
        }

        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var p95Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.95)).First();

        _output.WriteLine($"Redis Message Storage Performance (100 operations):");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");
    }

    [Fact]
    public async Task Redis_MessageRetrieval_CompletesWithin100ms()
    {
        // Arrange
        await SetupTestEnvironment();
        var messageRepository = _scope.ServiceProvider.GetRequiredService<IMessageRepository>();

        // Pre-populate with test messages
        var testMessages = new List<string>();
        for (int i = 0; i < 50; i++)
        {
            var message = new Message
            {
                ChannelId = TestChannelId,
                UserId = TestUserId,
                Nickname = TestNickname,
                Content = $"Retrieval test {i}",
                Type = MessageType.User,
                Timestamp = DateTime.UtcNow
            };
            var messageId = await messageRepository.AddMessageAsync(message);
            testMessages.Add(messageId);
        }

        var latencies = new List<long>();

        // Act & Assert - Test message history retrieval
        for (int i = 0; i < 20; i++)
        {
            var stopwatch = Stopwatch.StartNew();
            var (messages, hasMore, nextCursor) = await messageRepository.GetMessageHistoryAsync(TestChannelId, null, 20);
            stopwatch.Stop();

            latencies.Add(stopwatch.ElapsedMilliseconds);

            Assert.True(stopwatch.ElapsedMilliseconds < 100,
                $"Redis message retrieval took {stopwatch.ElapsedMilliseconds}ms, exceeding 100ms limit");
            Assert.NotEmpty(messages);
        }

        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();

        _output.WriteLine($"Redis Message Retrieval Performance (20 operations):");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
    }

    #endregion

    #region Concurrent Message Sending Tests

    [Fact]
    public async Task Concurrent_MessageSending_MaintainsPerformance()
    {
        // Arrange
        await SetupTestEnvironment();
        const int concurrentUsers = 10;
        const int messagesPerUser = 10;
        var allLatencies = new ConcurrentBag<long>();
        var tasks = new List<Task>();

        // Act
        for (int userId = 0; userId < concurrentUsers; userId++)
        {
            var userIdFinal = userId;
            var task = Task.Run(async () =>
            {
                var userLatencies = new List<long>();

                for (int msgId = 0; msgId < messagesPerUser; msgId++)
                {
                    var stopwatch = Stopwatch.StartNew();

                    try
                    {
                        await _messageService.SendMessageAsync(
                            TestChannelId,
                            $"{TestUserId}-{userIdFinal}",
                            $"{TestNickname}{userIdFinal}",
                            $"Concurrent message {msgId} from user {userIdFinal}");

                        stopwatch.Stop();
                        userLatencies.Add(stopwatch.ElapsedMilliseconds);
                        allLatencies.Add(stopwatch.ElapsedMilliseconds);
                    }
                    catch (InvalidOperationException ex) when (ex.Message.Contains("Rate limit"))
                    {
                        // Expected for concurrent testing - skip rate limited messages
                        stopwatch.Stop();
                    }

                    // Small delay to avoid overwhelming the system
                    await Task.Delay(50);
                }
            });

            tasks.Add(task);
        }

        await Task.WhenAll(tasks);

        // Assert
        var latenciesArray = allLatencies.ToArray();
        Assert.True(latenciesArray.Length > 0, "No messages were successfully sent");

        var avgLatency = latenciesArray.Average();
        var maxLatency = latenciesArray.Max();
        var p95Latency = latenciesArray.OrderBy(x => x).Skip((int)(latenciesArray.Length * 0.95)).FirstOrDefault();

        _output.WriteLine($"Concurrent Message Sending Performance ({latenciesArray.Length} successful messages):");
        _output.WriteLine($"  Users: {concurrentUsers}, Messages per user: {messagesPerUser}");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");
        _output.WriteLine($"  Success rate: {(double)latenciesArray.Length / (concurrentUsers * messagesPerUser) * 100:F1}%");

        Assert.True(avgLatency < MaxLatencyMs, $"Average concurrent latency {avgLatency:F2}ms exceeds {MaxLatencyMs}ms");
        Assert.True(p95Latency < MaxLatencyMs * 1.5, $"95th percentile concurrent latency {p95Latency}ms exceeds {MaxLatencyMs * 1.5}ms (allowing 50% overhead for concurrency)");
    }

    [Fact]
    public async Task HighThroughput_MessageSending_StressTest()
    {
        // Arrange
        await SetupTestEnvironment();
        const int totalMessages = 200;
        const int batchSize = 20;
        var allLatencies = new ConcurrentBag<long>();
        var successCount = 0;
        var rateLimitCount = 0;

        // Act - Send messages in batches to stress test the system
        for (int batch = 0; batch < totalMessages / batchSize; batch++)
        {
            var batchTasks = new List<Task>();

            for (int i = 0; i < batchSize; i++)
            {
                var messageIndex = batch * batchSize + i;
                var task = Task.Run(async () =>
                {
                    var stopwatch = Stopwatch.StartNew();

                    try
                    {
                        await _messageService.SendMessageAsync(
                            TestChannelId,
                            $"{TestUserId}-stress-{messageIndex % 5}", // Limit to 5 virtual users
                            $"StressUser{messageIndex % 5}",
                            $"Stress test message {messageIndex}");

                        stopwatch.Stop();
                        allLatencies.Add(stopwatch.ElapsedMilliseconds);
                        Interlocked.Increment(ref successCount);
                    }
                    catch (InvalidOperationException ex) when (ex.Message.Contains("Rate limit"))
                    {
                        Interlocked.Increment(ref rateLimitCount);
                        stopwatch.Stop();
                    }
                });

                batchTasks.Add(task);
            }

            await Task.WhenAll(batchTasks);

            // Small delay between batches to avoid overwhelming
            await Task.Delay(100);
        }

        // Assert
        var latenciesArray = allLatencies.ToArray();

        _output.WriteLine($"High Throughput Stress Test Results:");
        _output.WriteLine($"  Total attempted: {totalMessages}");
        _output.WriteLine($"  Successful: {successCount}");
        _output.WriteLine($"  Rate limited: {rateLimitCount}");
        _output.WriteLine($"  Success rate: {(double)successCount / totalMessages * 100:F1}%");

        if (latenciesArray.Length > 0)
        {
            var avgLatency = latenciesArray.Average();
            var maxLatency = latenciesArray.Max();
            var p95Latency = latenciesArray.OrderBy(x => x).Skip((int)(latenciesArray.Length * 0.95)).FirstOrDefault();
            var p99Latency = latenciesArray.OrderBy(x => x).Skip((int)(latenciesArray.Length * 0.99)).FirstOrDefault();

            _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
            _output.WriteLine($"  Maximum latency: {maxLatency}ms");
            _output.WriteLine($"  95th percentile: {p95Latency}ms");
            _output.WriteLine($"  99th percentile: {p99Latency}ms");

            // Under stress, we allow higher latencies but still validate reasonable performance
            Assert.True(avgLatency < MaxLatencyMs * 2, $"Average stress test latency {avgLatency:F2}ms exceeds {MaxLatencyMs * 2}ms");
            Assert.True(p95Latency < MaxLatencyMs * 3, $"95th percentile stress test latency {p95Latency}ms exceeds {MaxLatencyMs * 3}ms");
        }

        // Should have at least some successful messages
        Assert.True(successCount > totalMessages * 0.1, $"Success rate too low: {successCount}/{totalMessages}");
    }

    #endregion

    #region Helper Methods

    private async Task SetupTestEnvironment()
    {
        // Create test session
        var session = await _sessionService.CreateOrUpdateSessionAsync(TestNickname);
        Assert.NotNull(session);

        // Join user to channel - this will create the channel if it doesn't exist
        await _channelService.JoinChannelAsync(TestChannelId, session.Id);
    }

    private async Task<string> CreateAuthenticatedSession()
    {
        var session = await _sessionService.CreateOrUpdateSessionAsync(TestNickname);
        return session.Id;
    }

    private static long ExtractTimestampFromContent(string content)
    {
        var timestampPrefix = "timestamp:";
        var timestampIndex = content.IndexOf(timestampPrefix);
        if (timestampIndex >= 0)
        {
            var timestampStr = content.Substring(timestampIndex + timestampPrefix.Length);
            if (long.TryParse(timestampStr, out long timestamp))
            {
                return timestamp;
            }
        }
        return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    #endregion

    public void Dispose()
    {
        _scope?.Dispose();
        _client?.Dispose();
        _factory?.Dispose();
    }
}

/// <summary>
/// Test fixture for Redis container using TestContainers
/// </summary>
public class RedisPerformanceFixture : IAsyncLifetime
{
    private RedisContainer? _redisContainer;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        _redisContainer = new RedisBuilder()
            .WithImage("redis:7.0-alpine")
            .WithPortBinding(0, 6379)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(6379))
            .Build();

        await _redisContainer.StartAsync();
        ConnectionString = _redisContainer.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        if (_redisContainer != null)
        {
            await _redisContainer.StopAsync();
            await _redisContainer.DisposeAsync();
        }
    }
}

/// <summary>
/// SSE Event structure for parsing Server-Sent Events
/// </summary>
public class SSEEventData
{
    public string? Method { get; set; }
    public object? Params { get; set; }
    public string? Id { get; set; }
}

/// <summary>
/// Redis connection options for dependency injection
/// </summary>
public class RedisPerformanceConnectionOptions
{
    public string ConnectionString { get; set; } = string.Empty;
}