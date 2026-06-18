namespace LeaveManagement.Shared.Domain;

public interface INotificationService
{
    Task SendAsync(Guid recipientId, string message, CancellationToken ct = default);
}
