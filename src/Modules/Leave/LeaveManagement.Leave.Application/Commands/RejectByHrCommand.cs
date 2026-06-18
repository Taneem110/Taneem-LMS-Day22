using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByHrCommand(Guid LeaveRequestId, Guid HrId, string Reason);

public class RejectByHrCommandHandler(ILeaveRepository repository, IOutbox outbox, IApprovalRecorder approvalRecorder, INotificationService notifications)
{
    public async Task HandleAsync(RejectByHrCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new InvalidOperationException("A rejection reason is required.");

        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        leaveRequest.RejectByHr(command.HrId, command.Reason);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await approvalRecorder.RecordHrRejectionAsync(command.LeaveRequestId, command.HrId, command.Reason, ct);
        await notifications.SendAsync(leaveRequest.EmployeeId,
            $"Your leave request was rejected by HR. Reason: {command.Reason}", ct);
    }
}
