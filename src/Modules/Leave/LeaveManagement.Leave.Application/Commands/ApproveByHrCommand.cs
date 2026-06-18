using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record ApproveByHrCommand(Guid LeaveRequestId, Guid HrId, string Comment);

public class ApproveByHrCommandHandler(ILeaveRepository repository, IOutbox outbox, IApprovalRecorder approvalRecorder, INotificationService notifications)
{
    public async Task HandleAsync(ApproveByHrCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        var balance = await repository.GetBalanceAsync(leaveRequest.EmployeeId, leaveRequest.LeaveType, ct)
            ?? throw new KeyNotFoundException("Leave balance not found for the specified employee.");

        leaveRequest.ApproveByHr(command.HrId, command.Comment, balance);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await approvalRecorder.RecordHrApprovalAsync(command.LeaveRequestId, command.HrId, command.Comment, ct);
        await notifications.SendAsync(leaveRequest.EmployeeId,
            "Your leave request has been fully approved by HR.", ct);
    }
}
