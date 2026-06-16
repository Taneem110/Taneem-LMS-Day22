using Azure.Messaging.ServiceBus;
using LeaveManagement.Shared.Domain;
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

        var serviceBusConnection = configuration.GetConnectionString("ServiceBus");
        if (!string.IsNullOrEmpty(serviceBusConnection))
            services.AddSingleton(new ServiceBusClient(serviceBusConnection));

        services.AddScoped<IOutbox, EfOutbox>();
        services.AddHostedService<OutboxRelay>();

        return services;
    }
}
