using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Taproom.Health;

public class MemoryHealthCheck : IHealthCheck
{
    private readonly ILogger<MemoryHealthCheck> _logger;
    private const long WarningThresholdBytes = 400 * 1024 * 1024; // 400 MB
    private const long CriticalThresholdBytes = 450 * 1024 * 1024; // 450 MB

    public MemoryHealthCheck(ILogger<MemoryHealthCheck> logger)
    {
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var currentMemory = GC.GetTotalMemory(false);
            var allocatedMemory = GC.GetTotalAllocatedBytes();

            var data = new Dictionary<string, object>
            {
                ["current_memory_bytes"] = currentMemory,
                ["allocated_memory_bytes"] = allocatedMemory,
                ["warning_threshold_bytes"] = WarningThresholdBytes,
                ["critical_threshold_bytes"] = CriticalThresholdBytes,
                ["gc_gen0"] = GC.CollectionCount(0),
                ["gc_gen1"] = GC.CollectionCount(1),
                ["gc_gen2"] = GC.CollectionCount(2)
            };

            if (currentMemory >= CriticalThresholdBytes)
            {
                var message = $"Memory usage is critical: {currentMemory / (1024 * 1024)} MB";
                _logger.LogError(message);
                return Task.FromResult(HealthCheckResult.Unhealthy(message, data: data));
            }

            if (currentMemory >= WarningThresholdBytes)
            {
                var message = $"Memory usage is high: {currentMemory / (1024 * 1024)} MB";
                _logger.LogWarning(message);
                return Task.FromResult(HealthCheckResult.Degraded(message, data: data));
            }

            return Task.FromResult(HealthCheckResult.Healthy($"Memory usage is normal: {currentMemory / (1024 * 1024)} MB", data: data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Memory health check failed");
            return Task.FromResult(HealthCheckResult.Unhealthy("Memory health check failed", ex));
        }
    }
}