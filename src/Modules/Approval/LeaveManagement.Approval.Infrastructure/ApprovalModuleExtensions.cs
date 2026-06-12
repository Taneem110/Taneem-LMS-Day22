using LeaveManagement.Approval.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Approval.Infrastructure;

public static class ApprovalModuleExtensions
{
    public static IServiceCollection AddApprovalModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApprovalDbContext>(opt =>
            opt.UseSqlite(configuration.GetConnectionString("Default")));
        return services;
    }
}
