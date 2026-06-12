using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Infrastructure.BackgroundJobs;
using LeaveManagement.Leave.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Leave.Infrastructure;

public static class LeaveModuleExtensions
{
    public static IServiceCollection AddLeaveModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<LeaveDbContext>(opt =>
            opt.UseSqlite(configuration.GetConnectionString("Default")));
        services.AddScoped<ILeaveRepository, EfLeaveRepository>();
        services.AddHostedService<LeaveReminderWorker>();
        return services;
    }
}
