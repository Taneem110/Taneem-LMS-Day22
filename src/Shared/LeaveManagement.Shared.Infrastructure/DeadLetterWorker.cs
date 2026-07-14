using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Shared.Infrastructure;

/// <summary>
/// Drains dead-lettered messages from all leave-events subscriptions, logs them,
/// and removes them so the DLQ does not fill up and block new messages.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class DeadLetterWorker(
    ServiceBusClient client,
    ILogger<DeadLetterWorker> logger) : BackgroundService
{
    private const string TopicName = "leave-events";

    // Watch both downstream subscriptions so nothing is missed
    private static readonly string[] Subscriptions = ["approval", "notifications"];

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(Subscriptions.Select(sub => ProcessDlqAsync(sub, stoppingToken)));

    private async Task ProcessDlqAsync(string subscription, CancellationToken ct)
    {
        await using var receiver = client.CreateReceiver(
            TopicName, subscription,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });

        logger.LogInformation("DLQ worker started for {Topic}/{Subscription}", TopicName, subscription);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                // Block for up to 30 s waiting for a batch; returns empty if nothing arrives
                var messages = await receiver.ReceiveMessagesAsync(
                    maxMessages: 20,
                    maxWaitTime: TimeSpan.FromSeconds(30),
                    cancellationToken: ct);

                foreach (var msg in messages)
                {
                    logger.LogWarning(
                        "Dead-lettered message — Subscription: {Subscription}, " +
                        "Subject: {Subject}, MessageId: {MessageId}, " +
                        "Reason: {Reason}, Description: {Description}, Body: {Body}",
                        subscription,
                        msg.Subject, msg.MessageId,
                        msg.DeadLetterReason, msg.DeadLetterErrorDescription,
                        msg.Body.ToString());

                    // Complete removes from DLQ so it stays empty
                    await receiver.CompleteMessageAsync(msg, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "DLQ worker error for {Topic}/{Subscription} — retrying in 30 s",
                    TopicName, subscription);
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
        }

        logger.LogInformation("DLQ worker stopped for {Topic}/{Subscription}", TopicName, subscription);
    }
}
