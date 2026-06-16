using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Shared.Infrastructure.Outbox;

public class OutboxRelay(IServiceScopeFactory scopeFactory, ILogger<OutboxRelay> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await PublishPendingMessagesAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task PublishPendingMessagesAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SharedDbContext>();
        var client = scope.ServiceProvider.GetService<Azure.Messaging.ServiceBus.ServiceBusClient>();
        if (client is null) return;

        var pendingMessages = await db.OutboxMessages
            .Where(m => m.ProcessedAt == null)
            .ToListAsync(ct);

        foreach (var message in pendingMessages)
        {
           var queueName = message.EventType switch// Assuming queue name matches event type
           {
               "LeaveSubmitted" => "leave-submitted",
               "ManagerApproved" => "manager-approved",
               "HrApproved" => "hr-approved",
               _ => null
           };

           if (queueName is not null)
           {
              await using var sender = client.CreateSender(queueName);
              await sender.SendMessageAsync(new Azure.Messaging.ServiceBus.ServiceBusMessage(message.Payload), ct);
           }

           message.ProcessedAt = DateTime.UtcNow;
           logger.LogInformation("Published {EventType} to {Queue}", message.EventType, queueName ?? "unknown");

        }

        await db.SaveChangesAsync(ct);
    }
}
