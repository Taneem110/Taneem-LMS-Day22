using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Application.Queries;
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

        services.AddScoped<SubmitLeaveCommandHandler>();
        services.AddScoped<ApproveByManagerCommandHandler>();
        services.AddScoped<RejectByManagerCommandHandler>();
        services.AddScoped<ApproveByHrCommandHandler>();
        services.AddScoped<RejectByHrCommandHandler>();
        services.AddScoped<WithdrawLeaveCommandHandler>();
        services.AddScoped<CancelLeaveCommandHandler>();
        services.AddScoped<GetLeaveRequestsQueryHandler>();

        services.AddHostedService<LeaveReminderWorker>();

        return services;
    }
}
