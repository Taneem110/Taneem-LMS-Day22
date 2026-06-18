using System.Diagnostics;
using System.Text.Json;
using LeaveManagement.Shared.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;


namespace LeaveManagement.Shared.Infrastructure.Outbox;

public class EfOutbox(IServiceProvider serviceProvider) : IOutbox
{
    public async Task SaveAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SharedDbContext>();

        foreach (var e in events)
        {
            db.OutboxMessages.Add(new OutboxMessage
            {
                EventType    = e.GetType().Name,
                Payload      = JsonSerializer.Serialize(e, e.GetType()),
                TraceContext = Activity.Current?.Id
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
