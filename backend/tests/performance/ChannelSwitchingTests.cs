using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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

/*
 * Channel Switching Performance Tests
 * ==================================
 *
 * These tests validate that channel switching operations meet the <1s requirement
 * specified in the project guidelines.
 *
 * To run these tests:
 *   dotnet test --filter "FullyQualifiedName~ChannelSwitchingTests" --verbosity normal
 *
 * To run a specific test:
 *   dotnet test --filter "ChannelSwitching_EndToEnd_CompletesWithin1Second" --verbosity normal
 *
 * Requirements validated:
 * - Channel switching < 1s (end-to-end)
 * - Channel join/leave operations latency
 * - SSE reconnection performance for channel switching
 * - Concurrent channel operations
 * - Channel list loading performance
 * - Channel history loading performance
 * - Stress testing with multiple users
 *
 * Uses TestContainers for Redis to ensure realistic performance testing.
 */

/// <summary>
/// Performance tests for channel switching validating the <1s requirement.
/// Tests channel switching end-to-end including join/leave operations, SSE reconnection,
/// concurrent operations, and stress testing scenarios.
/// Uses TestContainers for realistic Redis testing and precise timing measurements.
/// </summary>
public class ChannelSwitchingTests : IClassFixture<RedisPerformanceFixture>, IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly RedisPerformanceFixture _redisFixture;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly IServiceScope _scope;
    private readonly IChannelService _channelService;
    private readonly IUserSessionService _sessionService;
    private readonly IMessageService _messageService;

    private const string TestChannelA = "channel-a";
    private const string TestChannelB = "channel-b";
    private const string TestChannelC = "channel-c";
    private const string TestUserId = "channel-switch-user";
    private const string TestNickname = "ChannelSwitchUser";
    private const int MaxChannelSwitchLatencyMs = 1000; // <1s requirement

    public ChannelSwitchingTests(RedisPerformanceFixture redisFixture, ITestOutputHelper output)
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
        _channelService = _scope.ServiceProvider.GetRequiredService<IChannelService>();
        _sessionService = _scope.ServiceProvider.GetRequiredService<IUserSessionService>();
        _messageService = _scope.ServiceProvider.GetRequiredService<IMessageService>();
    }

    #region End-to-End Channel Switching Performance Tests

    [Fact]
    public async Task ChannelSwitching_EndToEnd_CompletesWithin1Second()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();
        var latencies = new List<long>();

        // Pre-populate channels with messages for realistic testing
        await PopulateChannelsWithMessages();

        // Act & Assert - Test channel switching sequence
        var channels = new[] { TestChannelA, TestChannelB, TestChannelC };

        for (int round = 0; round < 20; round++) // Test multiple rounds
        {
            for (int i = 0; i < channels.Length; i++)
            {
                var targetChannel = channels[i];
                var stopwatch = Stopwatch.StartNew();

                // Perform complete channel switch: join new channel
                var joinRequest = new
                {
                    channelName = targetChannel
                };
                var json = JsonSerializer.Serialize(joinRequest);
                var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

                var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
                {
                    Content = httpContent
                };
                request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

                var response = await _client.SendAsync(request);

                stopwatch.Stop();
                latencies.Add(stopwatch.ElapsedMilliseconds);

                // Validate response
                Assert.True(response.IsSuccessStatusCode, $"Channel join failed for {targetChannel}");

                var responseContent = await response.Content.ReadAsStringAsync();
                var joinResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);
                Assert.True(joinResponse.TryGetProperty("channel", out var channel));
                Assert.True(joinResponse.TryGetProperty("recentMessages", out _));

                // Validate latency requirement
                Assert.True(stopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs,
                    $"Channel switch to {targetChannel} took {stopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs}ms limit");

                // Brief pause between switches to simulate realistic usage
                await Task.Delay(50);
            }
        }

        // Log statistics
        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var p95Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.95)).First();
        var p99Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.99)).First();

        _output.WriteLine($"End-to-End Channel Switching Performance ({latencies.Count} switches):");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");
        _output.WriteLine($"  99th percentile: {p99Latency}ms");

        // Strict validation of requirements
        Assert.True(avgLatency < MaxChannelSwitchLatencyMs, $"Average channel switch latency {avgLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs}ms");
        Assert.True(p95Latency < MaxChannelSwitchLatencyMs, $"95th percentile channel switch latency {p95Latency}ms exceeds {MaxChannelSwitchLatencyMs}ms");
        Assert.True(p99Latency < MaxChannelSwitchLatencyMs * 1.2, $"99th percentile channel switch latency {p99Latency}ms exceeds {MaxChannelSwitchLatencyMs * 1.2}ms");
    }

    [Fact]
    public async Task ChannelSwitching_WithSSEReconnection_CompletesWithin1Second()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();
        var channelSwitchLatencies = new ConcurrentBag<long>();
        var sseReconnectionLatencies = new ConcurrentBag<long>();

        // Pre-populate channels
        await PopulateChannelsWithMessages();

        var channels = new[] { TestChannelA, TestChannelB, TestChannelC };
        var totalSwitches = 15;

        for (int switchIndex = 0; switchIndex < totalSwitches; switchIndex++)
        {
            var targetChannel = channels[switchIndex % channels.Length];
            var overallStopwatch = Stopwatch.StartNew();

            // 1. Switch channel (join new channel)
            var channelSwitchStopwatch = Stopwatch.StartNew();

            var joinRequest = new { channelName = targetChannel };
            var json = JsonSerializer.Serialize(joinRequest);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
            {
                Content = httpContent
            };
            request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            var joinResponse = await _client.SendAsync(request);
            channelSwitchStopwatch.Stop();

            Assert.True(joinResponse.IsSuccessStatusCode, $"Channel join failed for {targetChannel}");

            // 2. Establish new SSE connection
            var sseStopwatch = Stopwatch.StartNew();

            var sseRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/channel/{targetChannel}");
            sseRequest.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            using var sseResponse = await _client.SendAsync(sseRequest, HttpCompletionOption.ResponseHeadersRead);
            sseStopwatch.Stop();

            overallStopwatch.Stop();

            // Validate SSE connection
            Assert.True(sseResponse.IsSuccessStatusCode, $"SSE connection failed for {targetChannel}");
            Assert.Equal("text/event-stream", sseResponse.Content.Headers.ContentType?.MediaType);

            // Record latencies
            channelSwitchLatencies.Add(channelSwitchStopwatch.ElapsedMilliseconds);
            sseReconnectionLatencies.Add(sseStopwatch.ElapsedMilliseconds);

            // Validate overall latency requirement
            Assert.True(overallStopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs,
                $"Complete channel switch with SSE reconnection took {overallStopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs}ms limit");

            // Test SSE stream is functional by reading initial data
            using var stream = await sseResponse.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);

            var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            try
            {
                var line = await reader.ReadLineAsync();
                // Should receive some SSE data (heartbeat or messages)
                Assert.NotNull(line);
            }
            catch (OperationCanceledException)
            {
                // Acceptable if no immediate data
            }

            // Close SSE connection properly
            cts.Cancel();
        }

        // Analyze results
        var channelSwitchArray = channelSwitchLatencies.ToArray();
        var sseReconnectionArray = sseReconnectionLatencies.ToArray();

        var avgChannelSwitch = channelSwitchArray.Average();
        var avgSSEReconnection = sseReconnectionArray.Average();
        var maxChannelSwitch = channelSwitchArray.Max();
        var maxSSEReconnection = sseReconnectionArray.Max();

        _output.WriteLine($"Channel Switching with SSE Reconnection Performance ({totalSwitches} switches):");
        _output.WriteLine($"  Channel Switch - Average: {avgChannelSwitch:F2}ms, Max: {maxChannelSwitch}ms");
        _output.WriteLine($"  SSE Reconnection - Average: {avgSSEReconnection:F2}ms, Max: {maxSSEReconnection}ms");
        _output.WriteLine($"  Combined Average: {avgChannelSwitch + avgSSEReconnection:F2}ms");

        // Validate requirements
        Assert.True(avgChannelSwitch < MaxChannelSwitchLatencyMs * 0.7, $"Channel switch average {avgChannelSwitch:F2}ms too high");
        Assert.True(avgSSEReconnection < MaxChannelSwitchLatencyMs * 0.5, $"SSE reconnection average {avgSSEReconnection:F2}ms too high");
        Assert.True(avgChannelSwitch + avgSSEReconnection < MaxChannelSwitchLatencyMs,
            $"Combined average {avgChannelSwitch + avgSSEReconnection:F2}ms exceeds {MaxChannelSwitchLatencyMs}ms");
    }

    #endregion

    #region Channel Join/Leave Performance Tests

    [Fact]
    public async Task ChannelJoinLeave_Operations_CompletesWithinLatencyLimits()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();
        var joinLatencies = new List<long>();
        var leaveLatencies = new List<long>();

        var testChannels = new[] { "join-test-1", "join-test-2", "join-test-3", "join-test-4", "join-test-5" };

        // Act & Assert - Test join/leave cycle
        for (int cycle = 0; cycle < 25; cycle++)
        {
            var channelName = testChannels[cycle % testChannels.Length];

            // Test Channel Join
            var joinStopwatch = Stopwatch.StartNew();

            var joinRequest = new { channelName = channelName };
            var json = JsonSerializer.Serialize(joinRequest);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
            {
                Content = httpContent
            };
            request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            var joinResponse = await _client.SendAsync(request);
            joinStopwatch.Stop();

            Assert.True(joinResponse.IsSuccessStatusCode, $"Join failed for {channelName}");
            joinLatencies.Add(joinStopwatch.ElapsedMilliseconds);

            // Validate join latency
            Assert.True(joinStopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs * 0.5,
                $"Channel join took {joinStopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs * 0.5}ms limit");

            // Test Channel Leave
            var leaveStopwatch = Stopwatch.StartNew();

            var leaveRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/channels/{channelName}/leave");
            leaveRequest.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            var leaveResponse = await _client.SendAsync(leaveRequest);
            leaveStopwatch.Stop();

            Assert.True(leaveResponse.IsSuccessStatusCode, $"Leave failed for {channelName}");
            leaveLatencies.Add(leaveStopwatch.ElapsedMilliseconds);

            // Validate leave latency
            Assert.True(leaveStopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs * 0.3,
                $"Channel leave took {leaveStopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs * 0.3}ms limit");

            // Brief pause between cycles
            await Task.Delay(20);
        }

        // Log statistics
        var avgJoinLatency = joinLatencies.Average();
        var avgLeaveLatency = leaveLatencies.Average();
        var maxJoinLatency = joinLatencies.Max();
        var maxLeaveLatency = leaveLatencies.Max();

        _output.WriteLine($"Channel Join/Leave Performance ({joinLatencies.Count} operations each):");
        _output.WriteLine($"  Join - Average: {avgJoinLatency:F2}ms, Max: {maxJoinLatency}ms");
        _output.WriteLine($"  Leave - Average: {avgLeaveLatency:F2}ms, Max: {maxLeaveLatency}ms");

        // Performance validation
        Assert.True(avgJoinLatency < MaxChannelSwitchLatencyMs * 0.4,
            $"Average join latency {avgJoinLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 0.4}ms");
        Assert.True(avgLeaveLatency < MaxChannelSwitchLatencyMs * 0.2,
            $"Average leave latency {avgLeaveLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 0.2}ms");
    }

    #endregion

    #region Concurrent Channel Operations Tests

    [Fact]
    public async Task ConcurrentChannelSwitching_MultipleUsers_MaintainsPerformance()
    {
        // Arrange
        await SetupTestEnvironment();
        const int concurrentUsers = 10;
        const int switchesPerUser = 5;

        var allLatencies = new ConcurrentBag<long>();
        var successfulSwitches = new ConcurrentBag<bool>();
        var tasks = new List<Task>();

        var channels = new[] { "concurrent-a", "concurrent-b", "concurrent-c", "concurrent-d" };

        // Act - Simulate concurrent users switching channels
        for (int userId = 0; userId < concurrentUsers; userId++)
        {
            var userIdFinal = userId;
            var task = Task.Run(async () =>
            {
                var userNickname = $"ConcurrentUser{userIdFinal}";
                var session = await _sessionService.CreateOrUpdateSessionAsync(userNickname);
                var sessionCookie = session.Id;

                for (int switchId = 0; switchId < switchesPerUser; switchId++)
                {
                    var targetChannel = channels[(userIdFinal + switchId) % channels.Length];
                    var stopwatch = Stopwatch.StartNew();

                    try
                    {
                        var joinRequest = new { channelName = targetChannel };
                        var json = JsonSerializer.Serialize(joinRequest);
                        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

                        var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
                        {
                            Content = httpContent
                        };
                        request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

                        var response = await _client.SendAsync(request);
                        stopwatch.Stop();

                        if (response.IsSuccessStatusCode)
                        {
                            allLatencies.Add(stopwatch.ElapsedMilliseconds);
                            successfulSwitches.Add(true);
                        }
                        else
                        {
                            successfulSwitches.Add(false);
                        }
                    }
                    catch (Exception)
                    {
                        stopwatch.Stop();
                        successfulSwitches.Add(false);
                    }

                    // Stagger requests to avoid overwhelming
                    await Task.Delay(Random.Shared.Next(50, 150));
                }
            });

            tasks.Add(task);
        }

        await Task.WhenAll(tasks);

        // Assert and analyze results
        var latenciesArray = allLatencies.ToArray();
        var successCount = successfulSwitches.Count(x => x);
        var totalAttempts = concurrentUsers * switchesPerUser;

        Assert.True(latenciesArray.Length > 0, "No successful channel switches recorded");
        Assert.True(successCount >= totalAttempts * 0.8, $"Success rate too low: {successCount}/{totalAttempts}");

        var avgLatency = latenciesArray.Average();
        var maxLatency = latenciesArray.Max();
        var p95Latency = latenciesArray.OrderBy(x => x).Skip((int)(latenciesArray.Length * 0.95)).FirstOrDefault();

        _output.WriteLine($"Concurrent Channel Switching Performance:");
        _output.WriteLine($"  Users: {concurrentUsers}, Switches per user: {switchesPerUser}");
        _output.WriteLine($"  Successful switches: {successCount}/{totalAttempts} ({(double)successCount/totalAttempts*100:F1}%)");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");

        // Performance validation - allow some overhead for concurrency
        Assert.True(avgLatency < MaxChannelSwitchLatencyMs * 1.2,
            $"Concurrent average latency {avgLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 1.2}ms");
        Assert.True(p95Latency < MaxChannelSwitchLatencyMs * 1.5,
            $"Concurrent 95th percentile {p95Latency}ms exceeds {MaxChannelSwitchLatencyMs * 1.5}ms");
    }

    #endregion

    #region Channel List Loading Performance Tests

    [Fact]
    public async Task ChannelListLoading_Performance_CompletesWithinLimits()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();

        // Create multiple channels with varying activity levels
        var testChannels = new[]
        {
            "popular-channel", "gaming-channel", "tech-talk", "random-chat",
            "music-lovers", "sports-fans", "book-club", "movie-reviews"
        };

        // Populate channels with different message counts
        for (int i = 0; i < testChannels.Length; i++)
        {
            await _channelService.JoinChannelAsync(testChannels[i], TestUserId);

            // Add varying amounts of messages to simulate realistic usage
            var messageCount = (i + 1) * 10;
            for (int j = 0; j < messageCount; j++)
            {
                await _messageService.SendMessageAsync(testChannels[i], TestUserId, TestNickname,
                    $"Message {j} in {testChannels[i]}");
            }
        }

        var latencies = new List<long>();

        // Act & Assert - Test channel list loading performance
        for (int iteration = 0; iteration < 50; iteration++)
        {
            var stopwatch = Stopwatch.StartNew();

            var request = new HttpRequestMessage(HttpMethod.Get, "/api/channels");
            request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            var response = await _client.SendAsync(request);
            stopwatch.Stop();

            Assert.True(response.IsSuccessStatusCode, "Channel list request failed");

            var responseContent = await response.Content.ReadAsStringAsync();
            var channelListResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

            Assert.True(channelListResponse.TryGetProperty("channels", out var channels));
            Assert.True(channels.GetArrayLength() >= testChannels.Length, "Not all channels returned");

            latencies.Add(stopwatch.ElapsedMilliseconds);

            // Validate individual request latency
            Assert.True(stopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs * 0.3,
                $"Channel list loading took {stopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs * 0.3}ms limit");

            await Task.Delay(20); // Brief pause between requests
        }

        // Log statistics
        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var p95Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.95)).First();

        _output.WriteLine($"Channel List Loading Performance ({latencies.Count} requests):");
        _output.WriteLine($"  Channels loaded: {testChannels.Length}");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");

        // Performance validation
        Assert.True(avgLatency < MaxChannelSwitchLatencyMs * 0.2,
            $"Average channel list latency {avgLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 0.2}ms");
        Assert.True(p95Latency < MaxChannelSwitchLatencyMs * 0.3,
            $"95th percentile channel list latency {p95Latency}ms exceeds {MaxChannelSwitchLatencyMs * 0.3}ms");
    }

    #endregion

    #region Channel History Loading Performance Tests

    [Fact]
    public async Task ChannelHistoryLoading_Performance_CompletesWithinLimits()
    {
        // Arrange
        await SetupTestEnvironment();
        var sessionCookie = await CreateAuthenticatedSession();

        var historyTestChannel = "history-test-channel";
        await _channelService.JoinChannelAsync(historyTestChannel, TestUserId);

        // Populate channel with substantial message history
        const int messageCount = 200;
        for (int i = 0; i < messageCount; i++)
        {
            await _messageService.SendMessageAsync(historyTestChannel, TestUserId, TestNickname,
                $"Historical message #{i:D3} with some content to test realistic payload sizes");

            // Add small delay to ensure timestamp ordering
            if (i % 20 == 0) await Task.Delay(10);
        }

        var latencies = new List<long>();
        var messageCounts = new List<int>();

        // Act & Assert - Test history loading with different page sizes
        var pageSizes = new[] { 10, 20, 50 };

        for (int round = 0; round < 30; round++)
        {
            var pageSize = pageSizes[round % pageSizes.Length];
            var stopwatch = Stopwatch.StartNew();

            // Test through API endpoint - simulating channel switch with history load
            var joinRequest = new { channelName = historyTestChannel };
            var json = JsonSerializer.Serialize(joinRequest);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
            {
                Content = httpContent
            };
            request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

            var response = await _client.SendAsync(request);
            stopwatch.Stop();

            Assert.True(response.IsSuccessStatusCode, "Channel join with history failed");

            var responseContent = await response.Content.ReadAsStringAsync();
            var joinResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);

            Assert.True(joinResponse.TryGetProperty("recentMessages", out var recentMessages));
            var loadedMessageCount = recentMessages.GetArrayLength();

            latencies.Add(stopwatch.ElapsedMilliseconds);
            messageCounts.Add(loadedMessageCount);

            // Validate history loading latency
            Assert.True(stopwatch.ElapsedMilliseconds < MaxChannelSwitchLatencyMs * 0.8,
                $"Channel history loading took {stopwatch.ElapsedMilliseconds}ms, exceeding {MaxChannelSwitchLatencyMs * 0.8}ms limit");

            Assert.True(loadedMessageCount > 0, "No messages loaded in history");

            await Task.Delay(30); // Brief pause between requests
        }

        // Log statistics
        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var avgMessageCount = messageCounts.Average();
        var p95Latency = latencies.OrderBy(x => x).Skip((int)(latencies.Count * 0.95)).First();

        _output.WriteLine($"Channel History Loading Performance ({latencies.Count} requests):");
        _output.WriteLine($"  Total messages in channel: {messageCount}");
        _output.WriteLine($"  Average messages loaded: {avgMessageCount:F1}");
        _output.WriteLine($"  Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"  Maximum latency: {maxLatency}ms");
        _output.WriteLine($"  95th percentile: {p95Latency}ms");

        // Performance validation
        Assert.True(avgLatency < MaxChannelSwitchLatencyMs * 0.6,
            $"Average history loading latency {avgLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 0.6}ms");
        Assert.True(p95Latency < MaxChannelSwitchLatencyMs * 0.8,
            $"95th percentile history loading latency {p95Latency}ms exceeds {MaxChannelSwitchLatencyMs * 0.8}ms");
    }

    #endregion

    #region Stress Testing Scenarios

    [Fact]
    public async Task ChannelSwitching_StressTest_MaintainsPerformanceUnderLoad()
    {
        // Arrange
        await SetupTestEnvironment();
        const int maxConcurrentUsers = 25;
        const int totalChannelSwitches = 150;
        const int channelPoolSize = 8;

        var allLatencies = new ConcurrentBag<long>();
        var successCount = 0;
        var errorCount = 0;
        var channelPool = Enumerable.Range(1, channelPoolSize).Select(i => $"stress-channel-{i}").ToArray();

        // Pre-populate channels
        for (int i = 0; i < channelPoolSize; i++)
        {
            await _channelService.JoinChannelAsync(channelPool[i], TestUserId);

            // Add some messages to each channel
            for (int j = 0; j < 20; j++)
            {
                await _messageService.SendMessageAsync(channelPool[i], TestUserId, TestNickname,
                    $"Stress test message {j} in {channelPool[i]}");
            }
        }

        var tasks = new List<Task>();
        var semaphore = new SemaphoreSlim(maxConcurrentUsers); // Limit concurrent operations

        // Act - Generate high load of channel switching operations
        for (int switchIndex = 0; switchIndex < totalChannelSwitches; switchIndex++)
        {
            var switchIndexFinal = switchIndex;
            var task = Task.Run(async () =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var userNickname = $"StressUser{switchIndexFinal % maxConcurrentUsers}";
                    var session = await _sessionService.CreateOrUpdateSessionAsync(userNickname);
                    var sessionCookie = session.Id;

                    var targetChannel = channelPool[switchIndexFinal % channelPoolSize];
                    var stopwatch = Stopwatch.StartNew();

                    try
                    {
                        var joinRequest = new { channelName = targetChannel };
                        var json = JsonSerializer.Serialize(joinRequest);
                        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

                        var request = new HttpRequestMessage(HttpMethod.Post, "/api/channels/join")
                        {
                            Content = httpContent
                        };
                        request.Headers.Add("Cookie", $"TaproomSession={sessionCookie}");

                        var response = await _client.SendAsync(request);
                        stopwatch.Stop();

                        if (response.IsSuccessStatusCode)
                        {
                            allLatencies.Add(stopwatch.ElapsedMilliseconds);
                            Interlocked.Increment(ref successCount);
                        }
                        else
                        {
                            Interlocked.Increment(ref errorCount);
                        }
                    }
                    catch (Exception)
                    {
                        stopwatch.Stop();
                        Interlocked.Increment(ref errorCount);
                    }
                }
                finally
                {
                    semaphore.Release();
                }
            });

            tasks.Add(task);

            // Add some delay every few operations to create realistic load pattern
            if (switchIndex % 5 == 0)
            {
                await Task.Delay(50);
            }
        }

        await Task.WhenAll(tasks);

        // Assert and analyze results
        var latenciesArray = allLatencies.ToArray();

        _output.WriteLine($"Channel Switching Stress Test Results:");
        _output.WriteLine($"  Total attempts: {totalChannelSwitches}");
        _output.WriteLine($"  Successful: {successCount}");
        _output.WriteLine($"  Errors: {errorCount}");
        _output.WriteLine($"  Success rate: {(double)successCount / totalChannelSwitches * 100:F1}%");
        _output.WriteLine($"  Max concurrent users: {maxConcurrentUsers}");
        _output.WriteLine($"  Channel pool size: {channelPoolSize}");

        // Should have reasonable success rate under stress
        Assert.True(successCount >= totalChannelSwitches * 0.7,
            $"Success rate too low under stress: {successCount}/{totalChannelSwitches}");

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

            // Under stress, allow higher latencies but still validate reasonable performance
            Assert.True(avgLatency < MaxChannelSwitchLatencyMs * 2,
                $"Average stress test latency {avgLatency:F2}ms exceeds {MaxChannelSwitchLatencyMs * 2}ms");
            Assert.True(p95Latency < MaxChannelSwitchLatencyMs * 3,
                $"95th percentile stress test latency {p95Latency}ms exceeds {MaxChannelSwitchLatencyMs * 3}ms");
        }
    }

    #endregion

    #region Helper Methods

    private async Task SetupTestEnvironment()
    {
        // Create test session
        var session = await _sessionService.CreateOrUpdateSessionAsync(TestNickname);
        Assert.NotNull(session);

        // Create initial test channels
        var channels = new[] { TestChannelA, TestChannelB, TestChannelC };
        foreach (var channel in channels)
        {
            try
            {
                await _channelService.JoinChannelAsync(channel, session.Id);
            }
            catch
            {
                // Channel might already exist, ignore
            }
        }
    }

    private async Task<string> CreateAuthenticatedSession()
    {
        var session = await _sessionService.CreateOrUpdateSessionAsync(TestNickname);
        return session.Id;
    }

    private async Task PopulateChannelsWithMessages()
    {
        var channels = new[] { TestChannelA, TestChannelB, TestChannelC };

        foreach (var channel in channels)
        {
            // Add realistic message history to each channel
            for (int i = 0; i < 30; i++)
            {
                await _messageService.SendMessageAsync(channel, TestUserId, TestNickname,
                    $"Test message {i} in {channel} - simulating realistic chat history for performance testing");

                // Add small delays to create realistic timestamp distribution
                if (i % 5 == 0) await Task.Delay(10);
            }
        }
    }

    #endregion

    public void Dispose()
    {
        _scope?.Dispose();
        _client?.Dispose();
        _factory?.Dispose();
    }
}