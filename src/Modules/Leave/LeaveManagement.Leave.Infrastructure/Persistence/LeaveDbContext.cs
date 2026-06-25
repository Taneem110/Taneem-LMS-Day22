using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class LeaveDbContext(DbContextOptions<LeaveDbContext> options) : DbContext(options)
{
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeaveRequest>(e =>
        {
            e.ToTable("LeaveRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.EmployeeId).IsRequired();
            e.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.FromDate).IsRequired();
            e.Property(x => x.ToDate).IsRequired();
            e.Ignore(x => x.TotalDays);
            e.Ignore(x => x.DomainEvents);
            e.HasIndex(x => x.EmployeeId);
            e.HasIndex(x => x.Status);
        });

        modelBuilder.Entity<LeaveBalance>(e =>
        {
            e.ToTable("leave_balances");
            e.HasKey(x => new { x.EmployeeId, x.LeaveType });
            e.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.AvailableDays).IsRequired();
        });

        }
}

