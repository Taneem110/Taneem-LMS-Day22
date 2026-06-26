using LeaveManagement.Leave.Infrastructure.BackgroundJobs;
using LeaveManagement.Leave.Infrastructure.Persistence;
using LeaveManagement.Shared.Infrastructure;
using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LeaveManagement.Tests.Api;

public class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _leaveDbPath =
        Path.Combine(Path.GetTempPath(), $"lms-test-{Guid.NewGuid()}.db");
    private readonly string _sharedDbPath =
        Path.Combine(Path.GetTempPath(), $"lms-test-shared-{Guid.NewGuid()}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting = command-line priority — beats appsettings AND user secrets.
        // This ensures Program.cs sees a SQLite path and runs its seeding block.
        builder.UseSetting("ConnectionStrings:Default",    $"Data Source={_leaveDbPath}");
        builder.UseSetting("ENABLE_DEV_AUTH",              "true");
        builder.UseSetting("DisableRateLimiting",          "true");
        builder.UseSetting("ConnectionStrings:ServiceBus", "");
        builder.UseSetting("ServiceBus:Namespace",         "");

        // ConfigureTestServices runs AFTER the app's own DI setup, so these
        // replacements win over whatever AddLeaveModule/AddSharedInfrastructure registered.
        builder.ConfigureTestServices(services =>
        {
            // Re-point LeaveDbContext to the SQLite temp file
            ReplaceDbContext<LeaveDbContext>(services, $"Data Source={_leaveDbPath}");

            // SharedDbContext on its own file: EnsureCreated bails when it sees
            // any tables in a shared SQLite file, so infra_outbox would never get created.
            ReplaceDbContext<SharedDbContext>(services, $"Data Source={_sharedDbPath}");

            RemoveHostedService<OutboxRelay>(services);
            RemoveHostedService<LeaveReminderWorker>(services);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        // Fresh SQLite file — EnsureCreated creates infra_outbox unconditionally
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SharedDbContext>().Database.EnsureCreated();
        return host;
    }

    private static void ReplaceDbContext<TContext>(IServiceCollection services, string connectionString)
        where TContext : DbContext
    {
        var descriptor = services.SingleOrDefault(
            d => d.ServiceType == typeof(DbContextOptions<TContext>));
        if (descriptor is not null) services.Remove(descriptor);
        services.AddDbContext<TContext>(opt => opt.UseSqlite(connectionString));
    }

    private static void RemoveHostedService<T>(IServiceCollection services)
    {
        var descriptor = services.FirstOrDefault(d => d.ImplementationType == typeof(T));
        if (descriptor is not null) services.Remove(descriptor);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var path in new[] { _leaveDbPath, _sharedDbPath })
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            var f = path + suffix;
            if (File.Exists(f)) try { File.Delete(f); } catch { /* best-effort */ }
        }
    }
}
