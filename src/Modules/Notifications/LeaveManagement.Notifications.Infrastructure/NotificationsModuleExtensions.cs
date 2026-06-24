using Azure.Messaging.ServiceBus;
using LeaveManagement.Notifications.Application.Interfaces;
using LeaveManagement.Notifications.Infrastructure.Persistence;
using LeaveManagement.Notifications.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Notifications.Infrastructure;

public static class NotificationsModuleExtensions
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")!;
        services.AddDbContext<NotificationsDbContext>(opt =>
    {
        if (connectionString.StartsWith("Data Source="))
            opt.UseSqlite(connectionString);
        else
            opt.UseSqlServer(connectionString);
    });
        services.AddScoped<INotificationService, EmailNotificationService>();
        services.AddHostedService<NotificationsWorker>();

        return services;
    }
}
