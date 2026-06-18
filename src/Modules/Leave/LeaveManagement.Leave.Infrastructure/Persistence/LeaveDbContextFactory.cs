using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class LeaveDbContextFactory : IDesignTimeDbContextFactory<LeaveDbContext>
{
    public LeaveDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                 ?? "Data Source=lms-dev.db";
        var builder = new DbContextOptionsBuilder<LeaveDbContext>();
        if (cs.StartsWith("Data Source=")) builder.UseSqlite(cs);
        else builder.UseSqlServer(cs);
        return new LeaveDbContext(builder.Options);
    }
}
