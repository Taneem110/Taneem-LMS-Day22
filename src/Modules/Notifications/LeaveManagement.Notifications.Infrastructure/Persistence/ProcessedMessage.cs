namespace LeaveManagement.Notifications.Infrastructure.Persistence;

public class ProcessedMessage
{
    public string MessageId { get; private set; } = default!;
    public DateTimeOffset ProcessedAt { get; private set; }

    private ProcessedMessage() { }

    public static ProcessedMessage Create(string messageId) =>
        new() { MessageId = messageId, ProcessedAt = DateTimeOffset.UtcNow };
}
