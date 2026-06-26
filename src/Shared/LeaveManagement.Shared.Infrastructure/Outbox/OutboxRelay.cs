using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Shared.Infrastructure.Outbox;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class OutboxRelay(IServiceScopeFactory scopeFactory, ILogger<OutboxRelay> logger) : BackgroundService
{
    private static readonly ActivitySource Source = new("LeaveManagement.OutboxRelay");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingMessagesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "OutboxRelay failed — will retry in 10 s");
            }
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

        await using var sender = client.CreateSender("leave-events");

        foreach (var message in pendingMessages)
        {
            ActivityContext parentContext = message.TraceContext is not null &&
                ActivityContext.TryParse(message.TraceContext, null, out var ctx)
                ? ctx : default;

            using var activity = Source.StartActivity(
                $"OutboxRelay.Publish {message.EventType}",
                ActivityKind.Producer,
                parentContext);

            var sbMessage = new Azure.Messaging.ServiceBus.ServiceBusMessage(message.Payload)
            {
                Subject = message.EventType
            };
            await sender.SendMessageAsync(sbMessage, ct);

            message.ProcessedAt = DateTime.UtcNow;
            logger.LogInformation("Published {EventType} to leave-events topic", message.EventType);
        }

        await db.SaveChangesAsync(ct);
    }
}
