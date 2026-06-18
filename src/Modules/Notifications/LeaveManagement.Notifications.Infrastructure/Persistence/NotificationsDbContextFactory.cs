using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Notifications.Infrastructure.Persistence;

public class NotificationsDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                 ?? "Data Source=lms-dev.db";
        var builder = new DbContextOptionsBuilder<NotificationsDbContext>();
        if (cs.StartsWith("Data Source=")) builder.UseSqlite(cs);
        else builder.UseSqlServer(cs);
        return new NotificationsDbContext(builder.Options);
    }
}
