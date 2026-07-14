using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Polly;
using Polly.Retry;
using Polly.CircuitBreaker;

namespace LeaveManagement.Shared.Infrastructure.Outbox;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class OutboxRelay : BackgroundService
{
    private static readonly ActivitySource Source = new("LeaveManagement.OutboxRelay");

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxRelay> _logger;
    private readonly ResiliencePipeline _pipeline;

    public OutboxRelay(IServiceScopeFactory scopeFactory, ILogger<OutboxRelay> logger)
    {
        _scopeFactory = scopeFactory;
        _logger       = logger;

        // 3 retries with exponential back-off; circuit breaker trips after 50% failure rate
        // over 5+ calls in 30 s and stays open for 60 s so a sustained SB outage doesn't
        // spam the error log on every 10-second poll cycle.
        _pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay            = TimeSpan.FromSeconds(3),
                BackoffType      = DelayBackoffType.Exponential,
                UseJitter        = true,
                OnRetry          = args =>
                {
                    logger.LogWarning(
                        "Service Bus send retry {Attempt}/3 (delay {Delay:N1}s)",
                        args.AttemptNumber, args.RetryDelay.TotalSeconds);
                    return ValueTask.CompletedTask;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio      = 0.5,
                SamplingDuration  = TimeSpan.FromSeconds(30),
                MinimumThroughput = 5,
                BreakDuration     = TimeSpan.FromSeconds(60),
                OnOpened = args =>
                {
                    logger.LogError(
                        "Service Bus circuit breaker OPEN — outbox relay paused for {Break:N0}s",
                        args.BreakDuration.TotalSeconds);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    logger.LogInformation("Service Bus circuit breaker CLOSED — outbox relay resumed");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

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
                _logger.LogError(ex, "OutboxRelay failed — will retry in 10 s");
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task PublishPendingMessagesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db          = scope.ServiceProvider.GetRequiredService<SharedDbContext>();
        var client      = scope.ServiceProvider.GetService<Azure.Messaging.ServiceBus.ServiceBusClient>();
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

            await _pipeline.ExecuteAsync(
                async token => await sender.SendMessageAsync(sbMessage, token),
                ct);

            message.ProcessedAt = DateTime.UtcNow;
            _logger.LogInformation("Published {EventType} to leave-events topic", message.EventType);
        }

        await db.SaveChangesAsync(ct);
    }
}
