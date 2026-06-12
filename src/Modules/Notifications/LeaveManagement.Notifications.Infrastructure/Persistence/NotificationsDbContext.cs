using LeaveManagement.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Notifications.Infrastructure.Persistence;

public class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<LeaveAlert> LeaveAlerts => Set<LeaveAlert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeaveAlert>().ToTable("notify_alerts");
    }
}
