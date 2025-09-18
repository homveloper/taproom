using Microsoft.Extensions.Diagnostics.HealthChecks;
using Taproom.Repositories;
using Taproom.Repositories.Redis;

namespace Taproom.Health;

public class RedisHealthCheck : IHealthCheck
{
    private readonly IRedisConnectionFactory _connectionFactory;
    private readonly ILogger<RedisHealthCheck> _logger;

    public RedisHealthCheck(IRedisConnectionFactory connectionFactory, ILogger<RedisHealthCheck> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var database = _connectionFactory.GetDatabase();

            // Test basic connectivity
            var pingResult = await database.PingAsync();

            if (pingResult.TotalMilliseconds > 1000)
            {
                var warningMessage = $"Redis ping took {pingResult.TotalMilliseconds}ms (slow)";
                _logger.LogWarning(warningMessage);
                return HealthCheckResult.Degraded(warningMessage, data: new Dictionary<string, object>
                {
                    ["ping_time_ms"] = pingResult.TotalMilliseconds,
                    ["status"] = "slow"
                });
            }

            // Test stream operations (core functionality)
            var testKey = "health:check:stream";
            await database.StreamAddAsync(testKey, "test", "value");
            await database.KeyDeleteAsync(testKey);

            return HealthCheckResult.Healthy("Redis is healthy", data: new Dictionary<string, object>
            {
                ["ping_time_ms"] = pingResult.TotalMilliseconds,
                ["status"] = "healthy"
            });
        }
        catch (Exception ex)
        {
            var errorMessage = $"Redis health check failed: {ex.Message}";
            _logger.LogError(ex, errorMessage);
            return HealthCheckResult.Unhealthy(errorMessage, ex, data: new Dictionary<string, object>
            {
                ["status"] = "unhealthy",
                ["error"] = ex.Message
            });
        }
    }
}