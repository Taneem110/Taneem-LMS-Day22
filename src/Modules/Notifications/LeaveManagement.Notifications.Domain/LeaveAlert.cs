namespace LeaveManagement.Notifications.Domain;

public class LeaveAlert
{
    public Guid Id { get; private set; }
    public Guid RecipientId { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public AlertStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }

    private LeaveAlert() { }

    public static LeaveAlert Create(Guid recipientId, string message) => new()
    {
        Id          = Guid.NewGuid(),
        RecipientId = recipientId,
        Message     = message,
        Status      = AlertStatus.Pending,
        CreatedAt   = DateTime.UtcNow
    };

    public void MarkSent()
    {
        Status = AlertStatus.Sent;
        SentAt = DateTime.UtcNow;
    }

}

public enum AlertStatus { Pending, Sent, Failed }
