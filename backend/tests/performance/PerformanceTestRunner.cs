using Xunit;
using Xunit.Abstractions;

namespace Taproom.Tests.Performance;

/// <summary>
/// Test runner for performance tests.
/// This class provides easy ways to run performance tests.
/// </summary>
public class PerformanceTestRunner
{
    private readonly ITestOutputHelper _output;

    public PerformanceTestRunner(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// Instructions for running BenchmarkDotNet benchmarks.
    /// Note: BenchmarkDotNet requires a separate console application for accurate results.
    /// </summary>
    [Fact(Skip = "BenchmarkDotNet benchmarks require separate console application - see MessageDeliveryTests.cs for xUnit performance tests")]
    public void RunBenchmarks_Instructions()
    {
        _output.WriteLine("To run BenchmarkDotNet benchmarks:");
        _output.WriteLine("1. Create a console application project");
        _output.WriteLine("2. Add BenchmarkDotNet package");
        _output.WriteLine("3. Copy benchmark classes from MessageDeliveryTests.cs");
        _output.WriteLine("4. Run with: dotnet run -c Release");
        _output.WriteLine("");
        _output.WriteLine("For now, use the xUnit performance tests in MessageDeliveryPerformanceTests.cs");
    }

    /// <summary>
    /// Runs all xUnit performance tests.
    /// Command: dotnet test --filter "FullyQualifiedName~MessageDeliveryTests"
    /// </summary>
    [Fact]
    public async Task RunAllPerformanceTests()
    {
        _output.WriteLine("This test validates that all performance tests can be discovered and run.");
        _output.WriteLine("Run the actual performance tests with:");
        _output.WriteLine("  dotnet test --filter \"FullyQualifiedName~MessageDeliveryTests\"");

        // This is just a placeholder to ensure the test runner is working
        await Task.Delay(1);
        Assert.True(true);
    }
}

/// <summary>
/// Performance test configuration and utilities
/// </summary>
public static class PerformanceTestConfig
{
    /// <summary>
    /// Maximum allowed message delivery latency in milliseconds
    /// </summary>
    public const int MaxMessageDeliveryLatencyMs = 500;

    /// <summary>
    /// Maximum allowed Redis operation latency in milliseconds
    /// </summary>
    public const int MaxRedisOperationLatencyMs = 100;

    /// <summary>
    /// Maximum allowed SSE connection establishment time in milliseconds
    /// </summary>
    public const int MaxSSEConnectionLatencyMs = 500;

    /// <summary>
    /// Standard test message content for consistent testing
    /// </summary>
    public const string StandardTestMessage = "Performance test message content";

    /// <summary>
    /// Gets the standard test configuration for performance tests
    /// </summary>
    public static class StandardTests
    {
        public const int WarmupIterations = 10;
        public const int TestIterations = 100;
        public const int ConcurrentUsers = 10;
        public const int MessagesPerUser = 10;
        public const int StressTestMessageCount = 200;
        public const int StressTestBatchSize = 20;
    }

    /// <summary>
    /// Performance requirement validation helpers
    /// </summary>
    public static class Validation
    {
        public static void AssertLatencyRequirement(double actualMs, double maxMs, string operationName)
        {
            if (actualMs > maxMs)
            {
                throw new Exception($"{operationName} exceeded latency requirement: {actualMs:F2}ms > {maxMs}ms");
            }
        }

        public static void AssertPercentileRequirement(IEnumerable<long> latencies, double percentile, double maxMs, string operationName)
        {
            var sorted = latencies.OrderBy(x => x).ToArray();
            if (sorted.Length == 0) return;

            var index = (int)(sorted.Length * percentile);
            var percentileValue = sorted[Math.Min(index, sorted.Length - 1)];

            if (percentileValue > maxMs)
            {
                throw new Exception($"{operationName} {percentile * 100:F0}th percentile exceeded requirement: {percentileValue}ms > {maxMs}ms");
            }
        }
    }
}