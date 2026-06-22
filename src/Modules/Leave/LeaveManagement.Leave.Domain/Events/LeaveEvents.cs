using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Domain.Events;

public record LeaveSubmitted(Guid LeaveRequestId, Guid EmployeeId, DateOnly FromDate, DateOnly ToDate) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record ManagerApproved(Guid LeaveRequestId, Guid ManagerId, string Comment, Guid EmployeeId) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record ManagerRejected(Guid LeaveRequestId, Guid ManagerId, string Reason, Guid EmployeeId) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record HrApproved(Guid LeaveRequestId, Guid HrId, string Comment, Guid EmployeeId) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record HrRejected(Guid LeaveRequestId, Guid HrId, string Reason, Guid EmployeeId) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record LeaveWithdrawn(Guid LeaveRequestId, Guid EmployeeId) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record LeaveCancelled(Guid LeaveRequestId, Guid EmployeeId, DateOnly CancelledOn) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredAt { get; } = DateTime.UtcNow;

    
}
