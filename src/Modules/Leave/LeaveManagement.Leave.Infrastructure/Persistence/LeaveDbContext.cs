using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class LeaveDbContext(DbContextOptions<LeaveDbContext> options) : DbContext(options)
{
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<Employee>     Employees     => Set<Employee>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeaveRequest>(e =>
        {
            e.ToTable("LeaveRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.EmployeeId).IsRequired();
            e.Property(x => x.DesignatedManagerId).IsRequired(false);
            e.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.FromDate).IsRequired();
            e.Property(x => x.ToDate).IsRequired();
            e.Ignore(x => x.TotalDays);
            e.Ignore(x => x.DomainEvents);
            e.HasIndex(x => x.EmployeeId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.DesignatedManagerId);
            e.HasIndex(x => new { x.EmployeeId, x.Status })
             .HasDatabaseName("IX_LeaveRequests_EmployeeId_Status_Covering")
             .IncludeProperties(x => new { x.FromDate, x.ToDate, x.LeaveType, x.DesignatedManagerId });
            e.HasIndex(x => new { x.DesignatedManagerId, x.Status })
             .HasDatabaseName("IX_LeaveRequests_ManagerId_Status_Covering")
             .IncludeProperties(x => new { x.EmployeeId, x.FromDate, x.ToDate, x.LeaveType });
        });

        modelBuilder.Entity<LeaveBalance>(e =>
        {
            e.ToTable("leave_balances");
            e.HasKey(x => new { x.EmployeeId, x.LeaveType });
            e.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.AvailableDays).IsRequired();
        });

        modelBuilder.Entity<Employee>(e =>
        {
            e.ToTable("employees");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Role).HasMaxLength(20).IsRequired();
            e.Property(x => x.Department).HasMaxLength(100);
            e.Property(x => x.PasswordHash).IsRequired();
            e.Property(x => x.ManagerId).IsRequired(false);
            e.Property(x => x.Gender).HasMaxLength(10).IsRequired().HasDefaultValue("Other");
            // Self-referencing FK — no cascade delete to avoid cycles
            e.HasOne<Employee>()
             .WithMany()
             .HasForeignKey(x => x.ManagerId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
