using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class LeaveDbContextFactory : IDesignTimeDbContextFactory<LeaveDbContext>
{
    public LeaveDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LeaveDbContext>()
            .UseSqlite("Data Source=lms-dev.db")
            .Options;

        return new LeaveDbContext(options);
    }
}
