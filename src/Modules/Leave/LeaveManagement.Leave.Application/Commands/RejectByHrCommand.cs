using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByHrCommand(Guid LeaveRequestId, Guid HrId, string Reason);

public class RejectByHrCommandHandler(ILeaveRepository repository, IOutbox outbox, IApprovalRecorder approvalRecorder)
{
    public async Task HandleAsync(RejectByHrCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new InvalidOperationException("A rejection reason is required.");

        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct);

        if (leaveRequest is null)
            throw new InvalidOperationException("Leave request not found.");

        leaveRequest.RejectByHr(command.HrId, command.Reason);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await approvalRecorder.RecordHrRejectionAsync(command.LeaveRequestId, command.HrId, command.Reason, ct);
    }
}
