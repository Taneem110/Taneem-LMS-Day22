using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByManagerCommand(Guid LeaveRequestId, Guid ManagerId, string Reason);

public class RejectByManagerCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(RejectByManagerCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
