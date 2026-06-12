using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Shared.Infrastructure;

public static class SharedModuleExtensions
{
    public static IServiceCollection AddSharedInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<SharedDbContext>(opt =>
            opt.UseSqlite(configuration.GetConnectionString("Default")));
        services.AddHostedService<OutboxRelay>();
        return services;
    }
}
