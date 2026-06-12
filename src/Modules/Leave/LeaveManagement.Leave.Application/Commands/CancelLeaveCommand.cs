using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record CancelLeaveCommand(Guid LeaveRequestId);

public class CancelLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(CancelLeaveCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
