using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;
public record CancelLeaveCommand(Guid LeaveRequestId, DateOnly CancelledOn);

public class CancelLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox, INotificationService notifications)
{
    public async Task HandleAsync(CancelLeaveCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        var balance = await repository.GetBalanceAsync(leaveRequest.EmployeeId, leaveRequest.LeaveType, ct)
            ?? throw new KeyNotFoundException("Leave balance not found for this employee.");

        leaveRequest.Cancel(command.CancelledOn, balance);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await notifications.SendAsync(leaveRequest.EmployeeId,
            "Your approved leave has been successfully cancelled and your balance has been restored.", ct);
    }
}
