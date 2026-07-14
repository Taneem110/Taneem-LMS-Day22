using Azure.Identity;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LeaveManagement.Api.Health;

public class ServiceBusHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var connectionString = configuration.GetConnectionString("ServiceBus");
        var @namespace       = configuration["ServiceBus:Namespace"];

        if (string.IsNullOrEmpty(connectionString) && string.IsNullOrEmpty(@namespace))
            return HealthCheckResult.Healthy("Service Bus not configured — skipped");

        try
        {
            var adminClient = !string.IsNullOrEmpty(connectionString)
                ? new ServiceBusAdministrationClient(connectionString)
                : new ServiceBusAdministrationClient(@namespace!, new DefaultAzureCredential());

            await adminClient.GetNamespacePropertiesAsync(ct);
            return HealthCheckResult.Healthy("Service Bus namespace reachable");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Service Bus unreachable", ex);
        }
    }
}
