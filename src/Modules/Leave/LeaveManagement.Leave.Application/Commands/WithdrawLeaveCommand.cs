using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record WithdrawLeaveCommand(Guid LeaveRequestId);

public class WithdrawLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox, INotificationService notifications)
{
    public async Task HandleAsync(WithdrawLeaveCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        leaveRequest.Withdraw();

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await notifications.SendAsync(leaveRequest.EmployeeId,
            "Your leave request has been successfully withdrawn.", ct);
    }
}
