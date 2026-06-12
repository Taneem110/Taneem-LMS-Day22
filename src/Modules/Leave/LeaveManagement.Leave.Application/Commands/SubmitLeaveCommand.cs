using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record SubmitLeaveCommand(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);

public class SubmitLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public Task<Guid> HandleAsync(SubmitLeaveCommand command, CancellationToken ct = default)
        => throw new NotImplementedException();
}
