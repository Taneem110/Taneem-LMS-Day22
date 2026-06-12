using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record ApproveByHrCommand(Guid LeaveRequestId, Guid HrId, string Comment);

public class ApproveByHrCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task HandleAsync(ApproveByHrCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
