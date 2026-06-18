using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Shared.Infrastructure;

public class SharedDbContextFactory : IDesignTimeDbContextFactory<SharedDbContext>
{
    public SharedDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                 ?? "Data Source=lms-dev.db";
        var builder = new DbContextOptionsBuilder<SharedDbContext>();
        if (cs.StartsWith("Data Source=")) builder.UseSqlite(cs);
        else builder.UseSqlServer(cs);
        return new SharedDbContext(builder.Options);
    }
}
