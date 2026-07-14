using System.Diagnostics.CodeAnalysis;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using LeaveManagement.Shared.Domain;
using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Shared.Infrastructure;

[ExcludeFromCodeCoverage]
public static class SharedModuleExtensions
{
    public static IServiceCollection AddSharedInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")!;
        services.AddDbContext<SharedDbContext>(opt =>
        {
            if (connectionString.StartsWith("Data Source="))
                opt.UseSqlite(connectionString);
            else
                opt.UseSqlServer(connectionString);
        });

        var serviceBusConnection = configuration.GetConnectionString("ServiceBus");
        var serviceBusNamespace   = configuration["ServiceBus:Namespace"];
        var hasBus = !string.IsNullOrEmpty(serviceBusConnection) || !string.IsNullOrEmpty(serviceBusNamespace);

        if (!string.IsNullOrEmpty(serviceBusConnection))
            services.AddSingleton(new ServiceBusClient(serviceBusConnection));
        else if (!string.IsNullOrEmpty(serviceBusNamespace))
            services.AddSingleton(new ServiceBusClient(serviceBusNamespace, new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned)));

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IOutbox, EfOutbox>();
        services.AddHostedService<OutboxRelay>();

        if (hasBus)
            services.AddHostedService<DeadLetterWorker>();

        return services;
    }
}
