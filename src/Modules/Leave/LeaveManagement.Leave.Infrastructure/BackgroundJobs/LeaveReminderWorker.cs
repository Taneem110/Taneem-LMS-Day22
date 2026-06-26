using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;

namespace LeaveManagement.Leave.Infrastructure.BackgroundJobs;

[ExcludeFromCodeCoverage]
public class LeaveReminderWorker : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.CompletedTask;
}
