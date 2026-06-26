using System.Text.Json;
using Azure.Messaging.ServiceBus;
using LeaveManagement.Approval.Application.Interfaces;
using LeaveManagement.Approval.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Approval.Infrastructure;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class ApprovalSubscriberWorker(
    ServiceBusClient client,
    IServiceScopeFactory scopeFactory,
    ILogger<ApprovalSubscriberWorker> logger) : BackgroundService
{
    private ServiceBusProcessor? _processor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = client.CreateProcessor("leave-events", "approval",
            new ServiceBusProcessorOptions { MaxConcurrentCalls = 1 });

        _processor.ProcessMessageAsync += async args =>
        {
            var msgId   = args.Message.MessageId;
            var subject = args.Message.Subject;
            var payload = args.Message.Body.ToString();
            using var scope = scopeFactory.CreateScope();
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<ApprovalDbContext>();
                if (await db.ProcessedMessages.AnyAsync(p => p.MessageId == msgId, args.CancellationToken))
                {
                    logger.LogInformation("Duplicate approval message skipped: {MessageId}", msgId);
                    await args.CompleteMessageAsync(args.Message);
                    return;
                }

                var e = JsonSerializer.Deserialize<ApprovalEvent>(payload)!;
                var recorder = scope.ServiceProvider.GetRequiredService<IApprovalRecorder>();

                switch (subject)
                {
                    case "ManagerApproved":
                        await recorder.RecordManagerApprovalAsync(e.LeaveRequestId, e.ManagerId!.Value, e.Comment, args.CancellationToken);
                        break;
                    case "HrApproved":
                        await recorder.RecordHrApprovalAsync(e.LeaveRequestId, e.HrId!.Value, e.Comment, args.CancellationToken);
                        break;
                    case "ManagerRejected":
                        await recorder.RecordManagerRejectionAsync(e.LeaveRequestId, e.ManagerId!.Value, e.Reason, args.CancellationToken);
                        break;
                    case "HrRejected":
                        await recorder.RecordHrRejectionAsync(e.LeaveRequestId, e.HrId!.Value, e.Reason, args.CancellationToken);
                        break;
                    default:
                        await args.CompleteMessageAsync(args.Message);
                        return;
                }

                db.ProcessedMessages.Add(ProcessedMessage.Create(msgId));
                await db.SaveChangesAsync(args.CancellationToken);
                await args.CompleteMessageAsync(args.Message);
                logger.LogInformation("Approval recorded: {Subject} for {LeaveRequestId}", subject, e.LeaveRequestId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process approval message {Subject}", subject);
                await args.AbandonMessageAsync(args.Message);
            }
        };

        _processor.ProcessErrorAsync += args =>
        {
            logger.LogError(args.Exception, "ApprovalSubscriberWorker error");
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

    private record ApprovalEvent(
        Guid LeaveRequestId,
        Guid? ManagerId,
        Guid? HrId,
        string? Comment,
        string? Reason,
        Guid EmployeeId);
}
