using System.Text.Json;
using Azure.Messaging.ServiceBus;
using LeaveManagement.Approval.Infrastructure.Persistence;
using LeaveManagement.Shared.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Approval.Infrastructure;

public class ApprovalSubscriberWorker(
    ServiceBusClient client,
    IServiceScopeFactory scopeFactory,
    ILogger<ApprovalSubscriberWorker> logger) : BackgroundService
{
    private readonly List<ServiceBusProcessor> _processors = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queues = new[]
        {
            ("manager-approved",  (Func<string, IServiceScope, CancellationToken, Task>)HandleManagerApproved),
            ("hr-approved",       (Func<string, IServiceScope, CancellationToken, Task>)HandleHrApproved),
            ("manager-rejected",  (Func<string, IServiceScope, CancellationToken, Task>)HandleManagerRejected),
            ("hr-rejected",       (Func<string, IServiceScope, CancellationToken, Task>)HandleHrRejected),
        };

        foreach (var (queue, handler) in queues)
        {
            var processor = client.CreateProcessor(queue, new ServiceBusProcessorOptions { MaxConcurrentCalls = 1 });

            processor.ProcessMessageAsync += async args =>
            {
                var payload = args.Message.Body.ToString();
                var msgId   = args.Message.MessageId;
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

                    await handler(payload, scope, args.CancellationToken);

                    db.ProcessedMessages.Add(ProcessedMessage.Create(msgId));
                    await db.SaveChangesAsync(args.CancellationToken);
                    await args.CompleteMessageAsync(args.Message);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to process approval message from {Queue}", queue);
                    await args.AbandonMessageAsync(args.Message);
                }
            };

            processor.ProcessErrorAsync += args =>
            {
                logger.LogError(args.Exception, "Approval subscriber error on {Queue}", queue);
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

    private async Task HandleManagerApproved(string payload, IServiceScope scope, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<ApprovalEvent>(payload)!;
        var recorder = scope.ServiceProvider.GetRequiredService<IApprovalRecorder>();
        await recorder.RecordManagerApprovalAsync(e.LeaveRequestId, e.ManagerId ?? e.HrId!.Value, e.Comment ?? e.Reason, ct);
        logger.LogInformation("Approval recorded: ManagerApproved for {LeaveRequestId}", e.LeaveRequestId);
    }

    private async Task HandleHrApproved(string payload, IServiceScope scope, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<ApprovalEvent>(payload)!;
        var recorder = scope.ServiceProvider.GetRequiredService<IApprovalRecorder>();
        await recorder.RecordHrApprovalAsync(e.LeaveRequestId, e.HrId ?? e.ManagerId!.Value, e.Comment ?? e.Reason, ct);
        logger.LogInformation("Approval recorded: HrApproved for {LeaveRequestId}", e.LeaveRequestId);
    }

    private async Task HandleManagerRejected(string payload, IServiceScope scope, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<ApprovalEvent>(payload)!;
        var recorder = scope.ServiceProvider.GetRequiredService<IApprovalRecorder>();
        await recorder.RecordManagerRejectionAsync(e.LeaveRequestId, e.ManagerId ?? e.HrId!.Value, e.Comment ?? e.Reason, ct);
        logger.LogInformation("Approval recorded: ManagerRejected for {LeaveRequestId}", e.LeaveRequestId);
    }

    private async Task HandleHrRejected(string payload, IServiceScope scope, CancellationToken ct)
    {
        var e = JsonSerializer.Deserialize<ApprovalEvent>(payload)!;
        var recorder = scope.ServiceProvider.GetRequiredService<IApprovalRecorder>();
        await recorder.RecordHrRejectionAsync(e.LeaveRequestId, e.HrId ?? e.ManagerId!.Value, e.Comment ?? e.Reason, ct);
        logger.LogInformation("Approval recorded: HrRejected for {LeaveRequestId}", e.LeaveRequestId);
    }

    private record ApprovalEvent(
        Guid LeaveRequestId,
        Guid? ManagerId,
        Guid? HrId,
        string? Comment,
        string? Reason,
        Guid EmployeeId);
}
