using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record WithdrawLeaveCommand(Guid LeaveRequestId);

public class WithdrawLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public async Task HandleAsync(WithdrawLeaveCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct);

        if (leaveRequest is null)
            throw new InvalidOperationException("Leave request not found.");

        leaveRequest.Withdraw();

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
    }
}
