using Microsoft.Extensions.Diagnostics.HealthChecks;
using Taproom.Services;

namespace Taproom.Health;

public class ApplicationHealthCheck : IHealthCheck
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ApplicationHealthCheck> _logger;

    public ApplicationHealthCheck(IServiceProvider serviceProvider, ILogger<ApplicationHealthCheck> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var data = new Dictionary<string, object>
            {
                ["startup_time"] = DateTime.UtcNow,
                ["environment"] = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown",
                ["dotnet_version"] = Environment.Version.ToString(),
                ["machine_name"] = Environment.MachineName,
                ["processor_count"] = Environment.ProcessorCount
            };

            // Test critical services
            using var scope = _serviceProvider.CreateScope();

            // Test message service
            var messageService = scope.ServiceProvider.GetService<IMessageService>();
            if (messageService == null)
            {
                return HealthCheckResult.Unhealthy("MessageService not registered", data: data);
            }

            // Test channel service
            var channelService = scope.ServiceProvider.GetService<IChannelService>();
            if (channelService == null)
            {
                return HealthCheckResult.Unhealthy("ChannelService not registered", data: data);
            }

            // Test user session service
            var userSessionService = scope.ServiceProvider.GetService<IUserSessionService>();
            if (userSessionService == null)
            {
                return HealthCheckResult.Unhealthy("UserSessionService not registered", data: data);
            }

            // Test subscription service
            var subscriptionService = scope.ServiceProvider.GetService<IChannelSubscriptionService>();
            if (subscriptionService == null)
            {
                return HealthCheckResult.Unhealthy("ChannelSubscriptionService not registered", data: data);
            }

            data["services_status"] = "all_registered";
            return HealthCheckResult.Healthy("Application services are healthy", data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Application health check failed");
            return HealthCheckResult.Unhealthy("Application health check failed", ex);
        }
    }
}