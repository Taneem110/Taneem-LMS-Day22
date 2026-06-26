using System.Diagnostics.CodeAnalysis;
using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Application.Queries;
using LeaveManagement.Leave.Infrastructure.BackgroundJobs;
using LeaveManagement.Leave.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Leave.Infrastructure;

[ExcludeFromCodeCoverage]
public static class LeaveModuleExtensions
{
    public static IServiceCollection AddLeaveModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")!;
        services.AddDbContext<LeaveDbContext>(opt =>
        {
            if (connectionString.StartsWith("Data Source="))
                opt.UseSqlite(connectionString);
            else
                opt.UseSqlServer(connectionString);
        });

        services.AddScoped<ILeaveRepository, EfLeaveRepository>();
        services.AddScoped<IEmployeeRepository, EfEmployeeRepository>();

        services.AddScoped<SubmitLeaveCommandHandler>();
        services.AddScoped<ApproveByManagerCommandHandler>();
        services.AddScoped<RejectByManagerCommandHandler>();
        services.AddScoped<ApproveByHrCommandHandler>();
        services.AddScoped<RejectByHrCommandHandler>();
        services.AddScoped<WithdrawLeaveCommandHandler>();
        services.AddScoped<CancelLeaveCommandHandler>();
        services.AddScoped<GetLeaveRequestsQueryHandler>();
        services.AddScoped<GetLeaveRequestByIdQueryHandler>();
        services.AddScoped<GetLeaveBalancesQueryHandler>();


        services.AddHostedService<LeaveReminderWorker>();

        return services;
    }
}
