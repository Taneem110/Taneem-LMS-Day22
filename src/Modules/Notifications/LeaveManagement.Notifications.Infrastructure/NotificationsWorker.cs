using System.Text.Json;
using Azure.Messaging.ServiceBus;
using LeaveManagement.Notifications.Infrastructure.Persistence;
using LeaveManagement.Notifications.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Notifications.Infrastructure;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class NotificationsWorker(
    ServiceBusClient client,
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationsWorker> logger) : BackgroundService
{
    private static readonly Dictionary<string, string> Messages = new()
    {
        ["LeaveSubmitted"]  = "Your leave request has been submitted and is pending manager approval.",
        ["ManagerApproved"] = "Your leave request has been approved by the manager and is pending HR approval.",
        ["HrApproved"]      = "Your leave request has been fully approved by HR.",
        ["ManagerRejected"] = "Your leave request was rejected by the manager.",
        ["HrRejected"]      = "Your leave request was rejected by HR.",
        ["LeaveWithdrawn"]  = "Your leave request has been successfully withdrawn.",
        ["LeaveCancelled"]  = "Your approved leave has been cancelled and your balance has been restored.",
    };

    private ServiceBusProcessor? _processor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = client.CreateProcessor("leave-events", "notifications",
            new ServiceBusProcessorOptions { MaxConcurrentCalls = 1 });

        _processor.ProcessMessageAsync += async args =>
        {
            var msgId   = args.Message.MessageId;
            var subject = args.Message.Subject;
            var payload = args.Message.Body.ToString();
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

                if (!Messages.TryGetValue(subject, out var notificationMessage))
                {
                    await args.CompleteMessageAsync(args.Message);
                    return;
                }

                var e = JsonSerializer.Deserialize<LeaveEvent>(payload)!;
                var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
                await notifications.SendAsync(e.EmployeeId, notificationMessage, args.CancellationToken);

                db.ProcessedMessages.Add(ProcessedMessage.Create(msgId));
                await db.SaveChangesAsync(args.CancellationToken);
                await args.CompleteMessageAsync(args.Message);
                logger.LogInformation("Notification sent for {Subject} to {EmployeeId}", subject, e.EmployeeId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send notification for {Subject}", subject);
                await args.AbandonMessageAsync(args.Message);
            }
        };

        _processor.ProcessErrorAsync += args =>
        {
            logger.LogError(args.Exception, "NotificationsWorker error");
            return Task.CompletedTask;
        };

        await _processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
            await _processor.StopProcessingAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }

    private record LeaveEvent(Guid LeaveRequestId, Guid EmployeeId);
}
