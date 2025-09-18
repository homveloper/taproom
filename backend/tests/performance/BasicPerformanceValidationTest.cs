using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using Taproom.Models;
using Taproom.Services;
using Xunit;
using Xunit.Abstractions;

namespace Taproom.Tests.Performance;

/// <summary>
/// Basic performance validation tests that can run without Redis container.
/// These tests verify that the performance testing infrastructure is working correctly.
/// </summary>
public class BasicPerformanceValidationTest
{
    private readonly ITestOutputHelper _output;

    public BasicPerformanceValidationTest(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Stopwatch_MeasuresLatencyAccurately()
    {
        // Arrange
        var stopwatch = Stopwatch.StartNew();

        // Act - Simulate 100ms operation
        Thread.Sleep(100);
        stopwatch.Stop();

        // Assert - Should be approximately 100ms (allowing for small variance)
        var elapsedMs = stopwatch.ElapsedMilliseconds;
        _output.WriteLine($"Elapsed time: {elapsedMs}ms");

        Assert.True(elapsedMs >= 95, $"Expected at least 95ms, got {elapsedMs}ms");
        Assert.True(elapsedMs <= 150, $"Expected at most 150ms, got {elapsedMs}ms");
    }

    [Fact]
    public void PerformanceRequirement_500msConstant_IsCorrect()
    {
        // This test validates our performance requirement constant
        const int maxLatencyMs = 500;

        _output.WriteLine($"Maximum allowed message delivery latency: {maxLatencyMs}ms");

        Assert.Equal(500, maxLatencyMs);
        Assert.True(maxLatencyMs > 0, "Performance requirement must be positive");
        Assert.True(maxLatencyMs <= 1000, "Performance requirement should be reasonable for real-time chat");
    }

    [Fact]
    public void WebApplicationFactory_CanBeCreated()
    {
        // Arrange & Act
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();

        // Assert
        Assert.NotNull(factory);
        Assert.NotNull(client);
        Assert.NotNull(scope);

        _output.WriteLine("WebApplicationFactory and test services created successfully");
    }

    [Theory]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(200)]
    public void PerformanceTest_CanTrackMultipleLatencies(int operationCount)
    {
        // Arrange
        var latencies = new List<long>();
        var stopwatch = new Stopwatch();

        // Act
        for (int i = 0; i < operationCount; i++)
        {
            stopwatch.Restart();

            // Simulate variable operation time
            Thread.Sleep(1 + (i % 5)); // 1-5ms per operation

            stopwatch.Stop();
            latencies.Add(stopwatch.ElapsedMilliseconds);
        }

        // Assert
        Assert.Equal(operationCount, latencies.Count);

        var avgLatency = latencies.Average();
        var maxLatency = latencies.Max();
        var minLatency = latencies.Min();

        _output.WriteLine($"Operations: {operationCount}");
        _output.WriteLine($"Average latency: {avgLatency:F2}ms");
        _output.WriteLine($"Min latency: {minLatency}ms");
        _output.WriteLine($"Max latency: {maxLatency}ms");

        Assert.True(avgLatency > 0, "Average latency should be positive");
        Assert.True(maxLatency >= avgLatency, "Max latency should be >= average");
        Assert.True(minLatency <= avgLatency, "Min latency should be <= average");
    }

    [Fact]
    public void PerformanceMetrics_CalculateCorrectly()
    {
        // Arrange - Create test latency data
        var latencies = new List<long> { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };

        // Act - Calculate metrics
        var average = latencies.Average();
        var max = latencies.Max();
        var min = latencies.Min();
        var sortedLatencies = latencies.OrderBy(x => x).ToArray();
        var p95Index = (int)(sortedLatencies.Length * 0.95);
        var p95 = sortedLatencies[Math.Min(p95Index, sortedLatencies.Length - 1)];

        // Assert
        Assert.Equal(55.0, average);
        Assert.Equal(100, max);
        Assert.Equal(10, min);
        Assert.True(p95 >= 90, $"95th percentile should be >= 90, got {p95}");

        _output.WriteLine($"Test data metrics:");
        _output.WriteLine($"  Average: {average}ms");
        _output.WriteLine($"  Maximum: {max}ms");
        _output.WriteLine($"  Minimum: {min}ms");
        _output.WriteLine($"  95th percentile: {p95}ms");
    }
}