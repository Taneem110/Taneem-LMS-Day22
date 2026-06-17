using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record ApproveByManagerCommand(Guid LeaveRequestId, Guid ManagerId, string Comment);

public class ApproveByManagerCommandHandler(ILeaveRepository repository, IOutbox outbox, IApprovalRecorder approvalRecorder)
{
    public async Task HandleAsync(ApproveByManagerCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct);

        if (leaveRequest is null)
            throw new InvalidOperationException("Leave request not found.");

        leaveRequest.ApproveByManager(command.ManagerId, command.Comment);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await approvalRecorder.RecordManagerApprovalAsync(command.LeaveRequestId, command.ManagerId, command.Comment, ct);

    }
}
