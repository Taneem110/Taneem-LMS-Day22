using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Shared.Infrastructure;

public class SharedDbContext(DbContextOptions<SharedDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable("infra_outbox");
            e.HasIndex(x => x.ProcessedAt);
        });
    }
}
