using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record ApproveByManagerCommand(Guid LeaveRequestId, Guid ManagerId, string Comment);

public class ApproveByManagerCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(ApproveByManagerCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
