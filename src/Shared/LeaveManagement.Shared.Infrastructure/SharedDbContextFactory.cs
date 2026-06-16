using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Shared.Infrastructure;

public class SharedDbContextFactory : IDesignTimeDbContextFactory<SharedDbContext>
{
    public SharedDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SharedDbContext>()
            .UseSqlite("Data Source=lms-dev.db")
            .Options;

        return new SharedDbContext(options);
    }
}
