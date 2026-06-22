using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByManagerCommand(Guid LeaveRequestId, Guid ManagerId, string Reason);

public class RejectByManagerCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public async Task HandleAsync(RejectByManagerCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new InvalidOperationException("A rejection reason is required.");

        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        leaveRequest.RejectByManager(command.ManagerId, command.Reason);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
    }
}
