using System.Text.Json;
using Azure.Messaging.ServiceBus;
using LeaveManagement.Notifications.Infrastructure.Persistence;
using LeaveManagement.Shared.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Notifications.Infrastructure;

public class NotificationsWorker(
    ServiceBusClient client,
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationsWorker> logger) : BackgroundService
{
    private readonly List<ServiceBusProcessor> _processors = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queues = new Dictionary<string, (string message, bool hasEmployeeId)>
        {
            ["leave-submitted"]   = ("Your leave request has been submitted and is pending manager approval.", true),
            ["manager-approved"]  = ("Your leave request has been approved by the manager and is pending HR approval.", true),
            ["hr-approved"]       = ("Your leave request has been fully approved by HR.", true),
            ["manager-rejected"]  = ("Your leave request was rejected by the manager.", true),
            ["hr-rejected"]       = ("Your leave request was rejected by HR.", true),
            ["leave-withdrawn"]   = ("Your leave request has been successfully withdrawn.", true),
            ["leave-cancelled"]   = ("Your approved leave has been cancelled and your balance has been restored.", true),
        };

        foreach (var (queue, (message, _)) in queues)
        {
            var capturedQueue   = queue;
            var capturedMessage = message;

            var processor = client.CreateProcessor(queue, new ServiceBusProcessorOptions { MaxConcurrentCalls = 1 });

            processor.ProcessMessageAsync += async args =>
            {
                var payload = args.Message.Body.ToString();
                var msgId   = args.Message.MessageId;
                using var scope = scopeFactory.CreateScope();
                try
                {
                    var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
                    if (await db.ProcessedMessages.AnyAsync(p => p.MessageId == msgId, args.CancellationToken))
                    {
                        logger.LogInformation("Duplicate notification message skipped: {MessageId}", msgId);
                        await args.CompleteMessageAsync(args.Message);
                        return;
                    }

                    var e = JsonSerializer.Deserialize<LeaveEvent>(payload)!;
                    var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
                    await notifications.SendAsync(e.EmployeeId, capturedMessage, args.CancellationToken);

                    db.ProcessedMessages.Add(ProcessedMessage.Create(msgId));
                    await db.SaveChangesAsync(args.CancellationToken);
                    await args.CompleteMessageAsync(args.Message);
                    logger.LogInformation("Notification sent for {Queue} to {EmployeeId}", capturedQueue, e.EmployeeId);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to send notification from {Queue}", capturedQueue);
                    await args.AbandonMessageAsync(args.Message);
                }
            };

            processor.ProcessErrorAsync += args =>
            {
                logger.LogError(args.Exception, "Notifications worker error on {Queue}", queue);
                return Task.CompletedTask;
            };

            await processor.StartProcessingAsync(stoppingToken);
            _processors.Add(processor);
        }

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var p in _processors)
            await p.StopProcessingAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }

    private record LeaveEvent(Guid LeaveRequestId, Guid EmployeeId);
}
