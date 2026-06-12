using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record WithdrawLeaveCommand(Guid LeaveRequestId);

public class WithdrawLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(WithdrawLeaveCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
