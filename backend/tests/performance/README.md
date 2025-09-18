# Message Delivery Performance Tests

This directory contains comprehensive performance tests for the Taproom chat application's message delivery system. The tests validate that message delivery meets the requirement of **< 500ms** from send to receive.

## Test Categories

### 1. End-to-End Message Delivery Tests
- **`MessageDelivery_EndToEnd_CompletesWithin500ms`**: Tests complete message delivery pipeline (100 messages)
- **`MessageDelivery_EndToEndWithSSE_CompletesWithin500ms`**: Tests message delivery through SSE (50 messages)

### 2. SSE Delivery Latency Tests
- **`SSE_ConnectionEstablishment_CompletesWithin500ms`**: Tests SSE connection setup time
- **`SSE_FirstMessageDelivery_CompletesWithin500ms`**: Tests first message delivery through SSE

### 3. Redis Operations Performance Tests
- **`Redis_MessageStorage_CompletesWithin100ms`**: Tests Redis XADD operations (100 operations)
- **`Redis_MessageRetrieval_CompletesWithin100ms`**: Tests Redis XREVRANGE operations (20 operations)

### 4. Concurrent Message Sending Tests
- **`Concurrent_MessageSending_MaintainsPerformance`**: Tests 10 concurrent users sending 10 messages each
- **`HighThroughput_MessageSending_StressTest`**: Stress test with 200 messages in batches

### 5. BenchmarkDotNet Benchmarks
- **`SendSingleMessage`**: Microsecond-precision benchmarking of message sending
- **`GetMessageHistory`**: Microsecond-precision benchmarking of message retrieval

## Running the Tests

### Prerequisites
1. Docker installed and running (for Redis TestContainers)
2. .NET 8+ SDK
3. All dependencies restored: `dotnet restore`

### Running xUnit Performance Tests

```bash
# Run all performance tests
dotnet test --filter "FullyQualifiedName~MessageDeliveryTests" -v normal

# Run specific test category
dotnet test --filter "FullyQualifiedName~MessageDeliveryTests&TestCategory~EndToEnd" -v normal

# Run with detailed output
dotnet test --filter "FullyQualifiedName~MessageDeliveryTests" -v normal --logger "console;verbosity=detailed"
```

### Running BenchmarkDotNet Benchmarks

```bash
# Build in Release mode (required for accurate benchmarks)
dotnet build -c Release

# Run benchmarks (this will take several minutes)
dotnet run -c Release --project . -- --filter "*Benchmark*"

# Or run specific benchmark
dotnet run -c Release --project . -- --filter "*MessageDeliveryBenchmarks*"
```

### Running from Visual Studio / IDE
1. Set build configuration to **Release** for benchmarks
2. Run tests normally through Test Explorer
3. Note: Benchmarks may be skipped in IDE - use command line for accurate results

## Performance Requirements

### Primary Requirements
- **Message Delivery**: < 500ms end-to-end
- **SSE Connection**: < 500ms to establish
- **Redis Operations**: < 100ms per operation

### Performance Metrics Tracked
- **Average Latency**: Mean time across all operations
- **Maximum Latency**: Worst-case single operation time
- **95th Percentile**: 95% of operations complete within this time
- **99th Percentile**: 99% of operations complete within this time (stress tests only)
- **Throughput**: Messages processed per second
- **Success Rate**: Percentage of operations that complete successfully

## Test Environment

### Redis Container
- Uses `redis:7.0-alpine` image via TestContainers
- Automatically started/stopped for each test class
- Isolated environment per test run
- Connection string: Dynamically assigned port

### Application Under Test
- Full ASP.NET Core application using `WebApplicationFactory`
- Real Redis connection (not mocked)
- Production-like configuration
- In-process testing for accurate timing

## Understanding Test Results

### Successful Test Output
```
End-to-End Message Delivery Performance (100 messages):
  Average latency: 45.32ms
  Maximum latency: 127ms
  95th percentile: 89ms
```

### Failed Test Output
```
Message delivery took 623ms, exceeding 500ms limit
```

### Stress Test Tolerance
- Concurrent tests allow 50% higher latency (750ms max)
- Stress tests allow 2-3x higher latency due to contention
- Rate limiting is expected and handled gracefully

## Troubleshooting

### Common Issues

1. **Docker not running**
   ```
   Error: Docker daemon is not running
   Solution: Start Docker Desktop
   ```

2. **Port conflicts**
   ```
   Error: Port already in use
   Solution: TestContainers uses random ports automatically
   ```

3. **Slow performance in Debug mode**
   ```
   Solution: Run benchmarks in Release mode only
   dotnet run -c Release
   ```

4. **Intermittent failures**
   ```
   Possible causes:
   - System under load
   - Network latency
   - Docker resource limits

   Solution: Run tests on dedicated system or increase timeout tolerances
   ```

### Performance Debugging

1. **Enable detailed Redis logging**:
   ```bash
   # Add to appsettings.json
   "Logging": {
     "LogLevel": {
       "Taproom.Repositories.Redis": "Debug"
     }
   }
   ```

2. **Monitor system resources**:
   ```bash
   # CPU and memory usage
   htop

   # Docker container stats
   docker stats
   ```

3. **Check Redis performance**:
   ```bash
   # Connect to Redis container
   docker exec -it <redis-container> redis-cli

   # Monitor operations
   MONITOR

   # Check memory usage
   INFO memory
   ```

## Continuous Integration

### CI Pipeline Configuration
```yaml
# Example GitHub Actions
- name: Run Performance Tests
  run: |
    dotnet test --filter "FullyQualifiedName~MessageDeliveryTests" \
      --logger "trx;LogFileName=performance-results.trx" \
      --results-directory ./TestResults

- name: Run Benchmarks
  run: |
    dotnet run -c Release --project tests -- --filter "*Benchmark*" \
      --exporters json --artifacts ./BenchmarkResults
```

### Performance Regression Detection
- Track average latency over time
- Alert if 95th percentile exceeds thresholds
- Compare benchmark results between releases
- Monitor success rates under stress

## Extending the Tests

### Adding New Performance Tests
1. Inherit from appropriate base class or create new test class
2. Use `RedisFixture` for Redis container setup
3. Follow naming convention: `[Component]_[Scenario]_[ExpectedOutcome]`
4. Document performance requirements in test

### Custom Benchmarks
1. Add methods to `MessageDeliveryBenchmarks` class
2. Use `[Benchmark]` attribute
3. Set up data in `[GlobalSetup]`
4. Clean up in `[GlobalCleanup]`

### Performance Monitoring
1. Add custom metrics collection
2. Export results to monitoring systems
3. Set up alerting for performance regressions
4. Track performance trends over time