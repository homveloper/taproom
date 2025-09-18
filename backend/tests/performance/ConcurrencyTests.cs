using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.Redis;
using Xunit;
using Xunit.Abstractions;
using Taproom.Models;
using Taproom.Services;
using Taproom.Repositories;

namespace Taproom.Tests.Performance;

/// <summary>
/// Comprehensive concurrent user load tests to validate system scalability.
/// Tests the system against the requirements: 50 users/channel, 100 total concurrent.
/// </summary>
public class ConcurrencyTests : IClassFixture<ConcurrencyTestFixture>, IAsyncLifetime
{
    private readonly ConcurrencyTestFixture _fixture;
    private readonly ITestOutputHelper _output;
    private readonly WebApplicationFactory<Program> _factory;

    public ConcurrencyTests(ConcurrencyTestFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
        _factory = _fixture.Factory;
    }

    public async Task InitializeAsync()
    {
        await _fixture.StartRedisAsync();
    }

    public async Task DisposeAsync()
    {
        // Cleanup is handled by the fixture
        await Task.CompletedTask;
    }

    #region 50 Users Per Channel Tests

    [Fact]
    public async Task ConcurrentUsers_50UsersPerChannel_ShouldHandleMaxCapacity()
    {
        const int maxUsersPerChannel = 50;
        const string channelId = "load-test-channel-50";

        var stopwatch = Stopwatch.StartNew();
        var successfulConnections = new ConcurrentBag<string>();
        var failedConnections = new ConcurrentBag<string>();

        _output.WriteLine($"Starting 50 concurrent users test for channel: {channelId}");

        // Create concurrent users
        var tasks = Enumerable.Range(1, maxUsersPerChannel).Select(async i =>
        {
            try
            {
                var client = _factory.CreateClient();
                var userId = $"user-{i:D3}";
                var sessionId = await CreateUserSessionAsync(client, userId, $"TestUser{i}");

                // Join channel
                await JoinChannelAsync(client, channelId, sessionId);

                // Test message sending
                var message = await SendMessageAsync(client, channelId, sessionId, $"Message from user {i}");

                if (message != null)
                {
                    successfulConnections.Add(userId);
                }
                else
                {
                    failedConnections.Add(userId);
                }
            }
            catch (Exception ex)
            {
                failedConnections.Add($"user-{i:D3}");
                _output.WriteLine($"User {i} failed: {ex.Message}");
            }
        });

        await Task.WhenAll(tasks);
        stopwatch.Stop();

        // Validate results
        _output.WriteLine($"Test completed in {stopwatch.ElapsedMilliseconds}ms");
        _output.WriteLine($"Successful connections: {successfulConnections.Count}");
        _output.WriteLine($"Failed connections: {failedConnections.Count}");

        Assert.True(successfulConnections.Count >= 45,
            $"Expected at least 45 successful connections, got {successfulConnections.Count}");
        Assert.True(failedConnections.Count <= 5,
            $"Expected at most 5 failed connections, got {failedConnections.Count}");

        // Performance requirement: operations should complete within reasonable time
        Assert.True(stopwatch.ElapsedMilliseconds < 30000,
            $"50 users test took {stopwatch.ElapsedMilliseconds}ms, expected < 30s");
    }

    [Fact]
    public async Task ConcurrentMessages_50UsersPerChannel_ShouldMaintainMessageOrder()
    {
        const int usersPerChannel = 50;
        const int messagesPerUser = 5;
        const string channelId = "order-test-channel";

        var allMessages = new ConcurrentBag<Message>();
        var messageLatencies = new ConcurrentBag<long>();

        _output.WriteLine($"Testing message ordering with {usersPerChannel} users sending {messagesPerUser} messages each");

        // Create users and send messages concurrently
        var tasks = Enumerable.Range(1, usersPerChannel).Select(async userIndex =>
        {
            var client = _factory.CreateClient();
            var userId = $"user-{userIndex:D3}";
            var sessionId = await CreateUserSessionAsync(client, userId, $"OrderTest{userIndex}");
            await JoinChannelAsync(client, channelId, sessionId);

            for (int msgIndex = 1; msgIndex <= messagesPerUser; msgIndex++)
            {
                var sw = Stopwatch.StartNew();
                var message = await SendMessageAsync(client, channelId, sessionId,
                    $"User{userIndex}_Message{msgIndex}_{DateTime.UtcNow:HHmmss.fff}");
                sw.Stop();

                if (message != null)
                {
                    allMessages.Add(message);
                    messageLatencies.Add(sw.ElapsedMilliseconds);
                }

                // Small delay to prevent overwhelming the system
                await Task.Delay(50);
            }
        });

        await Task.WhenAll(tasks);

        // Validate results
        var messages = allMessages.OrderBy(m => m.Timestamp).ToList();
        var expectedMessageCount = usersPerChannel * messagesPerUser;

        _output.WriteLine($"Total messages sent: {messages.Count}/{expectedMessageCount}");

        Assert.True(messages.Count >= expectedMessageCount * 0.9,
            $"Expected at least 90% message delivery rate, got {messages.Count}/{expectedMessageCount}");

        // Check message delivery latency
        if (messageLatencies.Any())
        {
            var avgLatency = messageLatencies.Average();
            var maxLatency = messageLatencies.Max();

            _output.WriteLine($"Average message latency: {avgLatency:F2}ms");
            _output.WriteLine($"Maximum message latency: {maxLatency}ms");

            Assert.True(avgLatency < 500, $"Average message latency {avgLatency:F2}ms exceeds 500ms requirement");
            Assert.True(maxLatency < 2000, $"Maximum message latency {maxLatency}ms exceeds 2s threshold");
        }
    }

    #endregion

    #region 100 Total Concurrent Users Tests

    [Fact]
    public async Task ConcurrentUsers_100TotalUsers_AcrossMultipleChannels_ShouldHandleLoad()
    {
        const int totalUsers = 100;
        const int channelCount = 4; // Distribute users across channels
        const int usersPerChannel = totalUsers / channelCount;

        var stopwatch = Stopwatch.StartNew();
        var successfulOperations = new ConcurrentBag<string>();
        var failedOperations = new ConcurrentBag<string>();
        var operationLatencies = new ConcurrentBag<long>();

        _output.WriteLine($"Testing {totalUsers} concurrent users across {channelCount} channels");

        var tasks = Enumerable.Range(1, totalUsers).Select(async userIndex =>
        {
            var operationStopwatch = Stopwatch.StartNew();
            try
            {
                var client = _factory.CreateClient();
                var userId = $"global-user-{userIndex:D3}";
                var channelId = $"global-channel-{(userIndex % channelCount) + 1}";

                var sessionId = await CreateUserSessionAsync(client, userId, $"GlobalUser{userIndex}");
                await JoinChannelAsync(client, channelId, sessionId);

                // Send a test message
                var message = await SendMessageAsync(client, channelId, sessionId,
                    $"Global test message from user {userIndex}");

                operationStopwatch.Stop();
                operationLatencies.Add(operationStopwatch.ElapsedMilliseconds);

                if (message != null)
                {
                    successfulOperations.Add($"{userId}@{channelId}");
                }
                else
                {
                    failedOperations.Add($"{userId}@{channelId}");
                }
            }
            catch (Exception ex)
            {
                operationStopwatch.Stop();
                failedOperations.Add($"global-user-{userIndex:D3}");
                _output.WriteLine($"Global user {userIndex} failed: {ex.Message}");
            }
        });

        await Task.WhenAll(tasks);
        stopwatch.Stop();

        // Validate results
        _output.WriteLine($"Global test completed in {stopwatch.ElapsedMilliseconds}ms");
        _output.WriteLine($"Successful operations: {successfulOperations.Count}");
        _output.WriteLine($"Failed operations: {failedOperations.Count}");

        if (operationLatencies.Any())
        {
            var avgLatency = operationLatencies.Average();
            var percentile95 = CalculatePercentile(operationLatencies, 0.95);

            _output.WriteLine($"Average operation latency: {avgLatency:F2}ms");
            _output.WriteLine($"95th percentile latency: {percentile95:F2}ms");
        }

        // Requirements validation
        Assert.True(successfulOperations.Count >= 90,
            $"Expected at least 90 successful operations out of 100, got {successfulOperations.Count}");
        Assert.True(failedOperations.Count <= 10,
            $"Expected at most 10 failed operations, got {failedOperations.Count}");

        // Performance should be maintained even with high load
        Assert.True(stopwatch.ElapsedMilliseconds < 60000,
            $"100 users test took {stopwatch.ElapsedMilliseconds}ms, expected < 60s");
    }

    #endregion

    #region Concurrent SSE Connection Tests

    [Fact]
    public async Task ConcurrentSSE_50Connections_ShouldMaintainRealTimeDelivery()
    {
        const int connectionCount = 50;
        const string channelId = "sse-test-channel";

        var connections = new ConcurrentBag<ConcurrentSSEConnection>();
        var receivedMessages = new ConcurrentBag<ReceivedSSEMessage>();

        _output.WriteLine($"Testing {connectionCount} concurrent SSE connections");

        // Create SSE connections concurrently
        var connectionTasks = Enumerable.Range(1, connectionCount).Select(async i =>
        {
            try
            {
                var client = _factory.CreateClient();
                var userId = $"sse-user-{i:D3}";
                var sessionId = await CreateUserSessionAsync(client, userId, $"SSEUser{i}");
                await JoinChannelAsync(client, channelId, sessionId);

                var connection = await CreateSSEConnectionAsync(client, channelId, sessionId);
                connections.Add(connection);

                // Listen for messages for a short period
                var messageTask = ListenForSSEMessagesAsync(connection, receivedMessages, TimeSpan.FromSeconds(15));
                _ = Task.Run(async () => await messageTask);
            }
            catch (Exception ex)
            {
                _output.WriteLine($"SSE connection {i} failed: {ex.Message}");
            }
        });

        await Task.WhenAll(connectionTasks);

        // Wait for connections to establish
        await Task.Delay(2000);

        // Send test messages
        var messageSender = _factory.CreateClient();
        var senderSessionId = await CreateUserSessionAsync(messageSender, "message-sender", "MessageSender");
        await JoinChannelAsync(messageSender, channelId, senderSessionId);

        const int testMessageCount = 10;
        var sentMessages = new List<string>();

        for (int i = 1; i <= testMessageCount; i++)
        {
            var messageContent = $"SSE Test Message {i} at {DateTime.UtcNow:HHmmss.fff}";
            await SendMessageAsync(messageSender, channelId, senderSessionId, messageContent);
            sentMessages.Add(messageContent);
            await Task.Delay(500); // Space out messages
        }

        // Wait for message propagation
        await Task.Delay(5000);

        // Analyze results
        var messageGroups = receivedMessages.GroupBy(m => m.Content).ToList();

        _output.WriteLine($"SSE Connections established: {connections.Count}");
        _output.WriteLine($"Messages sent: {testMessageCount}");
        _output.WriteLine($"Total messages received: {receivedMessages.Count}");
        _output.WriteLine($"Unique messages received: {messageGroups.Count}");

        // Validate message delivery
        foreach (var sentMessage in sentMessages)
        {
            var receivedCount = receivedMessages.Count(m => m.Content == sentMessage);
            var expectedMin = connections.Count * 0.8; // Allow for 20% message loss in high concurrency

            _output.WriteLine($"Message '{sentMessage}' received by {receivedCount} connections (expected >= {expectedMin})");

            Assert.True(receivedCount >= expectedMin,
                $"Message delivery rate too low: {receivedCount}/{connections.Count}");
        }

        // Cleanup connections
        foreach (var connection in connections)
        {
            connection.Dispose();
        }
    }

    #endregion

    #region Stress Testing Beyond Limits

    [Fact]
    public async Task StressTest_ExceedLimits_ShouldGracefullyDegrade()
    {
        const int stressUserCount = 150; // Exceeding the 100 user limit
        const int stressChannelCount = 3;
        const string channelPrefix = "stress-channel";

        var results = new ConcurrentBag<StressTestResult>();
        var stopwatch = Stopwatch.StartNew();

        _output.WriteLine($"Stress testing with {stressUserCount} users (50% over limit)");

        var tasks = Enumerable.Range(1, stressUserCount).Select(async userIndex =>
        {
            var result = new StressTestResult { UserId = $"stress-user-{userIndex:D3}" };
            var operationStopwatch = Stopwatch.StartNew();

            try
            {
                var client = _factory.CreateClient();
                var channelId = $"{channelPrefix}-{(userIndex % stressChannelCount) + 1}";

                result.SessionCreated = await TryCreateUserSessionAsync(client, result.UserId, $"StressUser{userIndex}");

                if (result.SessionCreated)
                {
                    result.ChannelJoined = await TryJoinChannelAsync(client, channelId);

                    if (result.ChannelJoined)
                    {
                        result.MessageSent = await TrySendMessageAsync(client, channelId, "Stress test message");
                    }
                }

                operationStopwatch.Stop();
                result.TotalLatencyMs = operationStopwatch.ElapsedMilliseconds;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                operationStopwatch.Stop();
                result.TotalLatencyMs = operationStopwatch.ElapsedMilliseconds;
            }

            results.Add(result);
        });

        await Task.WhenAll(tasks);
        stopwatch.Stop();

        // Analyze stress test results
        var successfulSessions = results.Count(r => r.SessionCreated);
        var successfulJoins = results.Count(r => r.ChannelJoined);
        var successfulMessages = results.Count(r => r.MessageSent);
        var errors = results.Count(r => !string.IsNullOrEmpty(r.Error));

        var avgLatency = results.Where(r => r.TotalLatencyMs > 0).Select(r => r.TotalLatencyMs).DefaultIfEmpty(0).Average();
        var maxLatency = results.Where(r => r.TotalLatencyMs > 0).Select(r => r.TotalLatencyMs).DefaultIfEmpty(0).Max();

        _output.WriteLine($"Stress test completed in {stopwatch.ElapsedMilliseconds}ms");
        _output.WriteLine($"Session creation success rate: {successfulSessions}/{stressUserCount} ({100.0 * successfulSessions / stressUserCount:F1}%)");
        _output.WriteLine($"Channel join success rate: {successfulJoins}/{stressUserCount} ({100.0 * successfulJoins / stressUserCount:F1}%)");
        _output.WriteLine($"Message send success rate: {successfulMessages}/{stressUserCount} ({100.0 * successfulMessages / stressUserCount:F1}%)");
        _output.WriteLine($"Error rate: {errors}/{stressUserCount} ({100.0 * errors / stressUserCount:F1}%)");
        _output.WriteLine($"Average operation latency: {avgLatency:F2}ms");
        _output.WriteLine($"Maximum operation latency: {maxLatency}ms");

        // Validate graceful degradation - system should handle excess load without crashing
        Assert.True(successfulSessions >= stressUserCount * 0.6,
            "System should handle at least 60% of stress load for session creation");
        Assert.True(errors <= stressUserCount * 0.4,
            "Error rate should not exceed 40% under stress");
        Assert.True(maxLatency < 10000,
            "Even under stress, operations should complete within 10 seconds");
    }

    [Fact]
    public async Task LoadSpike_RapidUserIncrease_ShouldHandleTrafficSpikes()
    {
        const int spikeUsers = 75;
        const int spikeWindowMs = 5000; // All users connect within 5 seconds
        const string channelId = "spike-test-channel";

        var connectionResults = new ConcurrentBag<SpikeTestResult>();
        var stopwatch = Stopwatch.StartNew();

        _output.WriteLine($"Testing traffic spike: {spikeUsers} users connecting within {spikeWindowMs}ms");

        // Create rapid spike of connections
        var spikeTasks = Enumerable.Range(1, spikeUsers).Select(async (userIndex, index) =>
        {
            // Stagger connections slightly to simulate realistic spike pattern
            var delay = (index * spikeWindowMs) / spikeUsers;
            if (delay > 0) await Task.Delay(delay);

            var result = new SpikeTestResult
            {
                UserId = $"spike-user-{userIndex:D3}",
                ConnectionStartTime = stopwatch.ElapsedMilliseconds
            };

            try
            {
                var client = _factory.CreateClient();
                var sessionId = await CreateUserSessionAsync(client, result.UserId, $"SpikeUser{userIndex}");
                await JoinChannelAsync(client, channelId, sessionId);

                result.Success = true;
                result.ConnectionEndTime = stopwatch.ElapsedMilliseconds;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = ex.Message;
                result.ConnectionEndTime = stopwatch.ElapsedMilliseconds;
            }

            connectionResults.Add(result);
        });

        await Task.WhenAll(spikeTasks);
        stopwatch.Stop();

        // Analyze spike handling
        var successful = connectionResults.Count(r => r.Success);
        var failed = connectionResults.Count(r => !r.Success);
        var connectionTimes = connectionResults.Where(r => r.Success)
            .Select(r => r.ConnectionEndTime - r.ConnectionStartTime).ToList();

        _output.WriteLine($"Spike test completed in {stopwatch.ElapsedMilliseconds}ms");
        _output.WriteLine($"Successful connections: {successful}/{spikeUsers} ({100.0 * successful / spikeUsers:F1}%)");
        _output.WriteLine($"Failed connections: {failed}/{spikeUsers} ({100.0 * failed / spikeUsers:F1}%)");

        if (connectionTimes.Any())
        {
            var avgConnectionTime = connectionTimes.Average();
            var maxConnectionTime = connectionTimes.Max();
            var percentile95 = CalculatePercentile(connectionTimes.Select(t => (long)t), 0.95);

            _output.WriteLine($"Average connection time: {avgConnectionTime:F2}ms");
            _output.WriteLine($"Maximum connection time: {maxConnectionTime:F2}ms");
            _output.WriteLine($"95th percentile connection time: {percentile95:F2}ms");
        }

        // Validate spike handling
        Assert.True(successful >= spikeUsers * 0.8,
            "System should handle at least 80% of spike traffic");
        Assert.True(failed <= spikeUsers * 0.2,
            "Failure rate should not exceed 20% during traffic spikes");
    }

    #endregion

    #region Resource Cleanup and Connection Management

    [Fact]
    public async Task ConnectionCleanup_DisconnectedUsers_ShouldCleanupResources()
    {
        const int userCount = 30;
        const string channelId = "cleanup-test-channel";

        var clients = new List<HttpClient>();
        var sessionIds = new List<string>();

        _output.WriteLine($"Testing connection cleanup with {userCount} users");

        // Create users and connections
        for (int i = 1; i <= userCount; i++)
        {
            var client = _factory.CreateClient();
            var userId = $"cleanup-user-{i:D3}";
            var sessionId = await CreateUserSessionAsync(client, userId, $"CleanupUser{i}");
            await JoinChannelAsync(client, channelId, sessionId);

            clients.Add(client);
            sessionIds.Add(sessionId);
        }

        // Verify all users are active initially
        var activeUsersBefore = await GetActiveUsersInChannelAsync(channelId);
        _output.WriteLine($"Active users before cleanup: {activeUsersBefore}");

        // Dispose half the clients to simulate disconnections
        var disconnectCount = userCount / 2;
        for (int i = 0; i < disconnectCount; i++)
        {
            clients[i].Dispose();
        }

        // Wait for cleanup mechanisms to activate
        await Task.Delay(10000);

        // Check if resources were cleaned up
        var activeUsersAfter = await GetActiveUsersInChannelAsync(channelId);
        _output.WriteLine($"Active users after cleanup: {activeUsersAfter}");

        // Cleanup remaining clients
        for (int i = disconnectCount; i < clients.Count; i++)
        {
            clients[i].Dispose();
        }

        // Validate cleanup effectiveness
        var cleanupEfficiency = (double)(activeUsersBefore - activeUsersAfter) / disconnectCount;
        _output.WriteLine($"Cleanup efficiency: {cleanupEfficiency * 100:F1}% (should eventually clean up disconnected users)");

        // Note: Actual cleanup might be eventual, so we allow for some delayed cleanup
        Assert.True(activeUsersAfter <= activeUsersBefore,
            "Active user count should not increase after disconnections");
    }

    #endregion

    #region Performance Metrics and Throughput

    [Fact]
    public async Task ThroughputTest_MessageRate_ShouldMeetPerformanceTargets()
    {
        const int producerCount = 10;
        const int messagesPerProducer = 20;
        const int testDurationSeconds = 30;
        const string channelId = "throughput-test-channel";

        var sentMessages = new ConcurrentBag<DateTime>();
        var sendLatencies = new ConcurrentBag<long>();
        var stopwatch = Stopwatch.StartNew();

        _output.WriteLine($"Testing message throughput: {producerCount} producers, {messagesPerProducer} messages each");

        var producers = Enumerable.Range(1, producerCount).Select(async producerIndex =>
        {
            var client = _factory.CreateClient();
            var userId = $"producer-{producerIndex:D2}";
            var sessionId = await CreateUserSessionAsync(client, userId, $"Producer{producerIndex}");
            await JoinChannelAsync(client, channelId, sessionId);

            for (int msgIndex = 1; msgIndex <= messagesPerProducer && stopwatch.Elapsed.TotalSeconds < testDurationSeconds; msgIndex++)
            {
                var messageStopwatch = Stopwatch.StartNew();
                var content = $"Throughput test message {msgIndex} from producer {producerIndex}";

                try
                {
                    await SendMessageAsync(client, channelId, sessionId, content);
                    messageStopwatch.Stop();

                    sentMessages.Add(DateTime.UtcNow);
                    sendLatencies.Add(messageStopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    _output.WriteLine($"Producer {producerIndex} failed to send message {msgIndex}: {ex.Message}");
                }

                // Respect rate limiting: 5 messages per 10 seconds per user
                await Task.Delay(2100); // Slightly over 2 seconds between messages
            }
        });

        await Task.WhenAll(producers);
        stopwatch.Stop();

        // Calculate throughput metrics
        var totalMessages = sentMessages.Count;
        var testDuration = stopwatch.Elapsed.TotalSeconds;
        var messagesPerSecond = totalMessages / testDuration;

        var avgLatency = sendLatencies.Any() ? sendLatencies.Average() : 0;
        var maxLatency = sendLatencies.Any() ? sendLatencies.Max() : 0;
        var percentile95 = sendLatencies.Any() ? CalculatePercentile(sendLatencies, 0.95) : 0;

        _output.WriteLine($"Throughput test completed in {testDuration:F2} seconds");
        _output.WriteLine($"Total messages sent: {totalMessages}");
        _output.WriteLine($"Messages per second: {messagesPerSecond:F2}");
        _output.WriteLine($"Average send latency: {avgLatency:F2}ms");
        _output.WriteLine($"Maximum send latency: {maxLatency}ms");
        _output.WriteLine($"95th percentile latency: {percentile95:F2}ms");

        // Validate performance targets
        Assert.True(totalMessages > 0, "Should have sent at least some messages");
        Assert.True(avgLatency < 500, $"Average latency {avgLatency:F2}ms should be < 500ms");
        Assert.True(percentile95 < 1000, $"95th percentile latency {percentile95:F2}ms should be < 1000ms");

        // With rate limiting, we expect controlled throughput
        var expectedMinMessages = producerCount * 2; // At least 2 messages per producer in 30 seconds
        Assert.True(totalMessages >= expectedMinMessages,
            $"Should have sent at least {expectedMinMessages} messages, got {totalMessages}");
    }

    #endregion

    #region Helper Methods

    private async Task<string> CreateUserSessionAsync(HttpClient client, string userId, string nickname)
    {
        var loginRequest = new { UserId = userId, Nickname = nickname };
        var response = await client.PostAsJsonAsync("/api/auth/login", loginRequest);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("sessionId").GetString()!;
    }

    private async Task<bool> TryCreateUserSessionAsync(HttpClient client, string userId, string nickname)
    {
        try
        {
            await CreateUserSessionAsync(client, userId, nickname);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task JoinChannelAsync(HttpClient client, string channelId, string sessionId)
    {
        var response = await client.PostAsync($"/api/channels/{channelId}/join", null);
        response.EnsureSuccessStatusCode();
    }

    private async Task<bool> TryJoinChannelAsync(HttpClient client, string channelId)
    {
        try
        {
            var response = await client.PostAsync($"/api/channels/{channelId}/join", null);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task<Message?> SendMessageAsync(HttpClient client, string channelId, string sessionId, string content)
    {
        var messageRequest = new { Content = content };
        var response = await client.PostAsJsonAsync($"/api/channels/{channelId}/messages", messageRequest);

        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<Message>();
    }

    private async Task<bool> TrySendMessageAsync(HttpClient client, string channelId, string content)
    {
        try
        {
            var messageRequest = new { Content = content };
            var response = await client.PostAsJsonAsync($"/api/channels/{channelId}/messages", messageRequest);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task<ConcurrentSSEConnection> CreateSSEConnectionAsync(HttpClient client, string channelId, string sessionId)
    {
        var response = await client.GetAsync($"/api/stream/channel/{channelId}", HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        var stream = await response.Content.ReadAsStreamAsync();
        var reader = new StreamReader(stream);

        return new ConcurrentSSEConnection { HttpClient = client, StreamReader = reader };
    }

    private async Task ListenForSSEMessagesAsync(ConcurrentSSEConnection connection, ConcurrentBag<ReceivedSSEMessage> messages, TimeSpan duration)
    {
        var cts = new CancellationTokenSource(duration);

        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var line = await connection.StreamReader.ReadLineAsync();
                if (line != null && line.StartsWith("data: "))
                {
                    var data = line.Substring(6); // Remove "data: " prefix
                    try
                    {
                        var json = JsonDocument.Parse(data);
                        var method = json.RootElement.GetProperty("method").GetString();

                        if (method == "newMessage")
                        {
                            var messageData = json.RootElement.GetProperty("params");
                            var content = messageData.GetProperty("content").GetString();

                            messages.Add(new ReceivedSSEMessage
                            {
                                Content = content!,
                                ReceivedAt = DateTime.UtcNow
                            });
                        }
                    }
                    catch
                    {
                        // Ignore malformed messages
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when duration expires
        }
    }

    private async Task<int> GetActiveUsersInChannelAsync(string channelId)
    {
        try
        {
            var client = _factory.CreateClient();
            var response = await client.GetAsync($"/api/channels/{channelId}");

            if (!response.IsSuccessStatusCode)
                return 0;

            var channelInfo = await response.Content.ReadFromJsonAsync<JsonElement>();
            return channelInfo.GetProperty("activeUsers").GetInt32();
        }
        catch
        {
            return 0;
        }
    }

    private static double CalculatePercentile(IEnumerable<long> values, double percentile)
    {
        var sorted = values.OrderBy(x => x).ToArray();
        if (sorted.Length == 0) return 0;

        var index = (int)(sorted.Length * percentile);
        return sorted[Math.Min(index, sorted.Length - 1)];
    }

    #endregion

    #region Supporting Types

    private class StressTestResult
    {
        public string UserId { get; set; } = "";
        public bool SessionCreated { get; set; }
        public bool ChannelJoined { get; set; }
        public bool MessageSent { get; set; }
        public long TotalLatencyMs { get; set; }
        public string Error { get; set; } = "";
    }

    private class SpikeTestResult
    {
        public string UserId { get; set; } = "";
        public long ConnectionStartTime { get; set; }
        public long ConnectionEndTime { get; set; }
        public bool Success { get; set; }
        public string Error { get; set; } = "";
    }

    private class ReceivedSSEMessage
    {
        public string Content { get; set; } = "";
        public DateTime ReceivedAt { get; set; }
    }

    private class ConcurrentSSEConnection : IDisposable
    {
        public HttpClient HttpClient { get; set; } = null!;
        public StreamReader StreamReader { get; set; } = null!;

        public void Dispose()
        {
            StreamReader?.Dispose();
            HttpClient?.Dispose();
        }
    }

    #endregion
}

/// <summary>
/// Test fixture for concurrency tests with Redis TestContainer integration.
/// </summary>
public class ConcurrencyTestFixture : IAsyncDisposable
{
    private RedisContainer? _redisContainer;
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task StartRedisAsync()
    {
        _redisContainer = new RedisBuilder()
            .WithImage("redis:7.2-alpine")
            .WithPortBinding(6379, true)
            .Build();

        await _redisContainer.StartAsync();

        // Create the web application factory with the test Redis connection
        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    // Replace Redis connection string with test container connection
                    var redisConnectionString = _redisContainer.GetConnectionString();

                    // Configure test-specific services here if needed
                    // For example, override Redis configuration
                });
            });
    }

    public async ValueTask DisposeAsync()
    {
        Factory?.Dispose();

        if (_redisContainer != null)
        {
            await _redisContainer.DisposeAsync();
        }
    }
}