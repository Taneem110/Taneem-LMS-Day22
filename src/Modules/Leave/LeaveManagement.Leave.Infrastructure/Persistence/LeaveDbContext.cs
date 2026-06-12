using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class LeaveDbContext(DbContextOptions<LeaveDbContext> options) : DbContext(options)
{
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeaveRequest>().ToTable("leave_requests");
        modelBuilder.Entity<LeaveBalance>().ToTable("leave_balances");
    }
}
