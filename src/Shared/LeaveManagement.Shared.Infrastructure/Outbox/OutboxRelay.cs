using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Shared.Infrastructure.Outbox;

public class OutboxRelay(IServiceScopeFactory scopeFactory, ILogger<OutboxRelay> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // TODO: poll SharedDbContext.OutboxMessages every 5s, publish each, mark ProcessedAt
        throw new NotImplementedException();
    }
}
