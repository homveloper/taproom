# Concurrency Load Testing Documentation

## Overview

The `ConcurrencyTests.cs` file contains comprehensive load testing for validating the Taproom system's ability to handle concurrent users as specified in the requirements:

- **50 concurrent users per channel**
- **100 total concurrent users across the system**
- **Real-time message delivery under load**
- **SSE connection scalability**
- **Graceful degradation under stress**

## Test Categories

### 1. Channel Capacity Tests (50 Users Per Channel)

#### `ConcurrentUsers_50UsersPerChannel_ShouldHandleMaxCapacity`
- Tests exactly 50 concurrent users in a single channel
- Validates session creation, channel joining, and message sending
- Ensures at least 90% success rate
- Validates performance within 30-second timeout

#### `ConcurrentMessages_50UsersPerChannel_ShouldMaintainMessageOrder`
- Tests message ordering with 50 users sending 5 messages each (250 total messages)
- Validates message delivery rate (≥90% expected)
- Measures message latency (avg <500ms, max <2s)
- Ensures no message corruption or loss

### 2. System-Wide Capacity Tests (100 Total Users)

#### `ConcurrentUsers_100TotalUsers_AcrossMultipleChannels_ShouldHandleLoad`
- Distributes 100 users across 4 channels (25 users per channel)
- Tests global system capacity limits
- Validates cross-channel resource management
- Measures performance under maximum load

### 3. Real-Time Communication Tests

#### `ConcurrentSSE_50Connections_ShouldMaintainRealTimeDelivery`
- Creates 50 concurrent SSE connections
- Tests real-time message delivery to all connected clients
- Validates message fanout and broadcast capabilities
- Measures delivery consistency across connections

### 4. Stress Testing Beyond Limits

#### `StressTest_ExceedLimits_ShouldGracefullyDegrade`
- Tests 150 users (50% over the 100-user limit)
- Validates graceful degradation under overload
- Ensures system doesn't crash under stress
- Measures error rates and response times

#### `LoadSpike_RapidUserIncrease_ShouldHandleTrafficSpikes`
- Simulates rapid traffic spikes (75 users connecting within 5 seconds)
- Tests system resilience to sudden load increases
- Validates connection establishment under pressure

### 5. Resource Management Tests

#### `ConnectionCleanup_DisconnectedUsers_ShouldCleanupResources`
- Tests resource cleanup when users disconnect
- Validates memory and connection management
- Ensures no resource leaks under normal operations

#### `ThroughputTest_MessageRate_ShouldMeetPerformanceTargets`
- Measures sustained message throughput
- Validates performance under rate limiting (5 msg/10s per user)
- Tests system efficiency over extended periods

## Performance Criteria

### Latency Requirements
- **Message delivery**: < 500ms average
- **Connection establishment**: < 500ms
- **95th percentile**: < 1000ms for most operations

### Success Rate Requirements
- **Normal load**: ≥90% success rate
- **Stress conditions**: ≥60% success rate
- **Error tolerance**: ≤10% under normal load, ≤40% under stress

### Throughput Requirements
- Support specified user limits without degradation
- Maintain real-time message delivery
- Handle rate-limited message flow efficiently

## Running the Tests

### Prerequisites
```bash
# Ensure Redis TestContainer can run
docker version

# Restore packages
dotnet restore
```

### Running Individual Test Categories
```bash
# Run all concurrency tests
dotnet test --filter "FullyQualifiedName~ConcurrencyTests"

# Run specific test categories
dotnet test --filter "FullyQualifiedName~ConcurrentUsers_50UsersPerChannel"
dotnet test --filter "FullyQualifiedName~ConcurrentUsers_100TotalUsers"
dotnet test --filter "FullyQualifiedName~ConcurrentSSE"
dotnet test --filter "FullyQualifiedName~StressTest"
dotnet test --filter "FullyQualifiedName~ThroughputTest"
```

### Running with Detailed Output
```bash
# Run with verbose output
dotnet test --filter "FullyQualifiedName~ConcurrencyTests" --logger "console;verbosity=detailed"

# Run with test timing
dotnet test --filter "FullyQualifiedName~ConcurrencyTests" --logger "console;verbosity=normal" -- xUnit.ShowProgress=true
```

## Test Infrastructure

### TestContainers Integration
- Uses Redis TestContainer for realistic testing environment
- Automatically manages Redis lifecycle (start/stop)
- Provides isolated test environment per test run

### Test Fixtures
- `ConcurrencyTestFixture`: Manages Redis container and WebApplicationFactory
- Shared across all concurrency tests for efficiency
- Handles proper cleanup and resource management

### Performance Metrics Collection
- Latency measurements for all operations
- Success/failure rate tracking
- Throughput calculations
- Percentile analysis (95th percentile reporting)

## Test Configuration

### Timeouts and Limits
```csharp
public static class ConcurrencyTestConfig
{
    public const int MaxUserCountPerChannel = 50;
    public const int MaxTotalUsers = 100;
    public const int TestTimeoutSeconds = 60;
    public const int StressTestUsers = 150;
}
```

### Customization
The tests can be customized by modifying constants in the test file:
- User counts for different scenarios
- Timeout values for various operations
- Performance thresholds
- Rate limiting parameters

## Interpreting Results

### Success Criteria
✅ **PASS**: System meets all performance and capacity requirements
⚠️ **DEGRADED**: System works but with reduced performance
❌ **FAIL**: System cannot handle required load or has critical issues

### Key Metrics to Monitor
1. **Connection Success Rate**: Should be ≥90% under normal load
2. **Message Delivery Latency**: Should average <500ms
3. **System Stability**: No crashes or memory leaks
4. **Resource Cleanup**: Proper cleanup of disconnected users
5. **Error Handling**: Graceful degradation under stress

### Common Issues and Solutions

#### High Latency
- Check Redis connection performance
- Verify network configuration
- Monitor system resource usage

#### Low Success Rates
- Increase timeout values for slow environments
- Check rate limiting configuration
- Verify Redis capacity settings

#### Memory Issues
- Monitor connection cleanup effectiveness
- Check for resource leaks in long-running tests
- Verify proper disposal of test clients

## Integration with CI/CD

### Automated Testing
```yaml
# Example GitHub Actions step
- name: Run Concurrency Tests
  run: |
    dotnet test --filter "FullyQualifiedName~ConcurrencyTests" \
      --logger "trx;LogFileName=concurrency-results.trx" \
      --collect:"XPlat Code Coverage"
```

### Performance Regression Detection
- Run tests on every major commit
- Compare results against baseline metrics
- Alert on performance degradation >20%
- Track trends over time

## Troubleshooting

### Common Test Failures

1. **Redis Connection Issues**
   - Ensure Docker is running
   - Check port availability (6379)
   - Verify TestContainer setup

2. **Timeout Failures**
   - Increase test timeouts for slower environments
   - Check system resource availability
   - Monitor Redis performance

3. **Intermittent Failures**
   - Run tests multiple times to verify consistency
   - Check for race conditions in test setup
   - Verify proper test isolation

### Debug Configuration
```bash
# Run with debug output
ASPNETCORE_ENVIRONMENT=Development dotnet test --filter "FullyQualifiedName~ConcurrencyTests" -v detailed
```

This comprehensive load testing suite ensures the Taproom system can reliably handle the specified concurrent user loads while maintaining acceptable performance and user experience.