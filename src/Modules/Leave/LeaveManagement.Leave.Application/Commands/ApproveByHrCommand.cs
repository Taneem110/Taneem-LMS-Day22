using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record ApproveByHrCommand(Guid LeaveRequestId, Guid HrId, string Comment);

public class ApproveByHrCommandHandler(ILeaveRepository repository, IOutbox outbox)
{
    public async Task HandleAsync(ApproveByHrCommand command, CancellationToken ct = default)
    {
        var leaveRequest = await repository.GetByIdAsync(command.LeaveRequestId, ct)
            ?? throw new KeyNotFoundException("Leave request not found.");

        var balance = await repository.GetBalanceAsync(leaveRequest.EmployeeId, leaveRequest.LeaveType, ct);

        if (balance is null && leaveRequest.LeaveType != LeaveType.Unpaid)
            throw new KeyNotFoundException("Leave balance not found for the specified employee.");

        leaveRequest.ApproveByHr(command.HrId, command.Comment, balance);

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);
    }
}
