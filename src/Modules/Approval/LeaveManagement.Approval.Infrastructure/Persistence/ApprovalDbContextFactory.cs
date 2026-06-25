using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Approval.Infrastructure.Persistence;

public class ApprovalDbContextFactory : IDesignTimeDbContextFactory<ApprovalDbContext>
{
    public ApprovalDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                 ?? "Data Source=lms-dev.db";
        var builder = new DbContextOptionsBuilder<ApprovalDbContext>();
        if (cs.StartsWith("Data Source=")) builder.UseSqlite(cs);
        else builder.UseSqlServer(cs);
        return new ApprovalDbContext(builder.Options);
    }
}
