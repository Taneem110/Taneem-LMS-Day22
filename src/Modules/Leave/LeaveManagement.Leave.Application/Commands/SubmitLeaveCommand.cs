using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record SubmitLeaveCommand(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);

public class SubmitLeaveCommandHandler(ILeaveRepository repository, IOutbox outbox, INotificationService notifications)
{
    public async Task<Guid> HandleAsync(SubmitLeaveCommand command, CancellationToken ct = default)
    {
        var balance = await repository.GetBalanceAsync(command.EmployeeId, command.LeaveType, ct);

        if (balance is null)
            throw new InvalidOperationException("Leave balance not found for the specified employee .");

        if (await repository.HasOverlappingLeaveAsync(command.EmployeeId, command.FromDate, command.ToDate, ct))
            throw new InvalidOperationException("This leave request overlaps with an existing request.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var leaveRequest = LeaveRequest.Submit(
            command.EmployeeId,
            command.LeaveType,
            command.FromDate,
            command.ToDate,
            balance,
            today);

        await repository.AddAsync(leaveRequest, ct);
        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
        await notifications.SendAsync(command.EmployeeId,
            "Your leave request has been submitted and is pending manager approval.", ct);

        return leaveRequest.Id;
    }
}
