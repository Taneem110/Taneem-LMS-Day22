namespace LeaveManagement.Shared.Domain;

public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredAt { get; }
}

public interface IApprovalRecorder
{
    Task RecordManagerApprovalAsync(Guid leaveRequestId, Guid actorId, string? comment, CancellationToken ct = default);
    Task RecordHrApprovalAsync(Guid leaveRequestId, Guid actorId, string? comment, CancellationToken ct = default);
    Task RecordManagerRejectionAsync(Guid leaveRequestId, Guid actorId, string? reason, CancellationToken ct = default);
    Task RecordHrRejectionAsync(Guid leaveRequestId, Guid actorId, string? reason, CancellationToken ct = default);
}

