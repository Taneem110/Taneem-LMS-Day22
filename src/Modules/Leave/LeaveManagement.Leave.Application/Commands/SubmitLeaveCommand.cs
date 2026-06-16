using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record SubmitLeaveCommand(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);

public class SubmitLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public async Task<Guid> HandleAsync(SubmitLeaveCommand command, CancellationToken ct = default)
    {
        var balance = await repository.GetBalanceAsync(command.EmployeeId, command.LeaveType, ct);

        if (balance is null)
            throw new InvalidOperationException("Leave balance not found for the specified employee .");

        var leaveRequest = LeaveRequest.Submit(
            command.EmployeeId, 
            command.LeaveType, 
            command.FromDate, 
            command.ToDate, 
            balance);

        await repository.AddAsync(leaveRequest, ct);
        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);

        return leaveRequest.Id;
    }
}
