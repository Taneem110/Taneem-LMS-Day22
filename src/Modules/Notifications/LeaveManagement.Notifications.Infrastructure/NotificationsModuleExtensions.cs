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
        services.AddDbContext<NotificationsDbContext>(opt =>
            opt.UseSqlite(configuration.GetConnectionString("Default")));
        services.AddScoped<INotificationService, EmailNotificationService>();
        return services;
    }
}
