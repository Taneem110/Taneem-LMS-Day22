using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record RejectByHrCommand(Guid LeaveRequestId, Guid HrId, string Reason);

public class RejectByHrCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(RejectByHrCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
