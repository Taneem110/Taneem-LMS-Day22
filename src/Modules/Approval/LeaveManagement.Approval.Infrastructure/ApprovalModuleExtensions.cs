using System.Diagnostics.CodeAnalysis;
using LeaveManagement.Approval.Application.EventHandlers;
using LeaveManagement.Approval.Application.Interfaces;
using LeaveManagement.Approval.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Approval.Infrastructure;

[ExcludeFromCodeCoverage]
public static class ApprovalModuleExtensions
{
    public static IServiceCollection AddApprovalModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")!;
        services.AddDbContext<ApprovalDbContext>(opt =>
        {
            if (connectionString.StartsWith("Data Source="))
                opt.UseSqlite(connectionString);
            else
                opt.UseSqlServer(connectionString);
        });

        services.AddScoped<IApprovalRepository, EfApprovalRepository>();
        services.AddScoped<ManagerApprovedHandler>();
        services.AddScoped<HrApprovedHandler>();
        services.AddScoped<IApprovalRecorder, EfApprovalRecorder>();

        var hasBus = !string.IsNullOrEmpty(configuration.GetConnectionString("ServiceBus"))
                  || !string.IsNullOrEmpty(configuration["ServiceBus:Namespace"]);
        if (hasBus)
            services.AddHostedService<ApprovalSubscriberWorker>();

        return services;
    }
}
