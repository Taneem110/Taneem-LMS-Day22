using Microsoft.Extensions.Hosting;


namespace LeaveManagement.Leave.Infrastructure.BackgroundJobs;

public class LeaveReminderWorker : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.CompletedTask;
}
