using LeaveManagement.Approval.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Approval.Infrastructure.Persistence;

public class ApprovalDbContext(DbContextOptions<ApprovalDbContext> options) : DbContext(options)
{
    public DbSet<ApprovalStep> ApprovalSteps => Set<ApprovalStep>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApprovalStep>().ToTable("approval_steps");

        modelBuilder.Entity<ProcessedMessage>(e =>
        {
            e.ToTable("approval_processed_messages");
            e.HasKey(p => p.MessageId);
        });
    }
}
