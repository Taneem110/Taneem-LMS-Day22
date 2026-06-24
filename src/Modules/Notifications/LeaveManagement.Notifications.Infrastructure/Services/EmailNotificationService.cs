using LeaveManagement.Notifications.Application.Interfaces;
using LeaveManagement.Notifications.Domain;
using LeaveManagement.Notifications.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace LeaveManagement.Notifications.Infrastructure.Services;

public class EmailNotificationService(ILogger<EmailNotificationService> logger, NotificationsDbContext db) : INotificationService
{
    public async Task SendAsync(Guid recipientId, string message, CancellationToken ct = default)
    {
        var alert = LeaveAlert.Create(recipientId, message);
        db.LeaveAlerts.Add(alert);

        logger.LogInformation("Notification → {RecipientId}: {Message}", recipientId, message);

        alert.MarkSent();
        await db.SaveChangesAsync(ct);
    }
}
