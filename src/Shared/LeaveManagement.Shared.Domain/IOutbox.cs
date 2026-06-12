namespace LeaveManagement.Shared.Domain;

public interface IOutbox
{
    Task SaveAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default);
}
