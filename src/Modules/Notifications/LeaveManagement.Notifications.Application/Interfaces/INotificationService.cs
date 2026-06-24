namespace LeaveManagement.Notifications.Application.Interfaces;

public interface INotificationService
{
    Task SendAsync(Guid recipientId, string message, CancellationToken ct = default);
}
