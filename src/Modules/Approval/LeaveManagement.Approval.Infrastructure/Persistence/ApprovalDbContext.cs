using LeaveManagement.Approval.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Approval.Infrastructure.Persistence;

public class ApprovalDbContext(DbContextOptions<ApprovalDbContext> options) : DbContext(options)
{
    public DbSet<ApprovalStep> ApprovalSteps => Set<ApprovalStep>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApprovalStep>().ToTable("approval_steps");
    }
}
