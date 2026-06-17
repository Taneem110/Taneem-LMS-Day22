using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByManagerCommand(Guid LeaveRequestId, Guid ManagerId, string Reason);

public class RejectByManagerCommandHandler(ILeaveRepository repository, IOutbox outbox, IApprovalRecorder approvalRecorder)
{
    public async Task HandleAsync(RejectByManagerCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new InvalidOperationException("A rejection reason is required.");

        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct);

        if (leaveRequest is null)
            throw new InvalidOperationException("Leave request not found.");

        leaveRequest.RejectByManager(command.ManagerId, command.Reason);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await approvalRecorder.RecordManagerRejectionAsync(command.LeaveRequestId, command.ManagerId, command.Reason, ct);
    }
}
