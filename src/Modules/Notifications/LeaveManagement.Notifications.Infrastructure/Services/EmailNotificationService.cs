using LeaveManagement.Notifications.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Notifications.Infrastructure.Services;

public class EmailNotificationService(ILogger<EmailNotificationService> logger) : INotificationService
{
    public Task SendAsync(Guid recipientId, string message, CancellationToken ct = default)
        => throw new NotImplementedException();
}
