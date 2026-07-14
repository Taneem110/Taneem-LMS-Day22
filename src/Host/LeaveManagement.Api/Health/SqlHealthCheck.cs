using LeaveManagement.Leave.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LeaveManagement.Api.Health;

public class SqlHealthCheck(IServiceScopeFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var scope = factory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LeaveDbContext>();
            // Cheapest possible round-trip — just proves the connection is alive
            await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
            return HealthCheckResult.Healthy("SQL Server reachable");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQL Server unreachable", ex);
        }
    }
}
