using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;
public record CancelLeaveCommand(Guid LeaveRequestId, DateOnly CancelledOn);

public class CancelLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public async Task HandleAsync(CancelLeaveCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct);

        if (leaveRequest is null)
            throw new InvalidOperationException("Leave request not found.");

        var balance = await repository.GetBalanceAsync(leaveRequest.EmployeeId, leaveRequest.LeaveType, ct);

        if (balance is null)
            throw new InvalidOperationException("Leave balance not found for this employee.");

        leaveRequest.Cancel(command.CancelledOn, balance);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
    }
}
