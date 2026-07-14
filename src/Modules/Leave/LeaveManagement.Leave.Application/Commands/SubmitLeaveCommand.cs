using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Application.Commands;

public record SubmitLeaveCommand(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);

public class SubmitLeaveCommandHandler(
    ILeaveRepository     repository,
    IOutbox              outbox,
    IClock               clock,
    IEmployeeRepository  employees)
{
    public async Task<Guid> HandleAsync(SubmitLeaveCommand command, CancellationToken ct = default)
    {
        var balance = await repository.GetBalanceAsync(command.EmployeeId, command.LeaveType, ct);

        if (balance is null && command.LeaveType != LeaveType.Unpaid)
            throw new InvalidOperationException("Leave balance not found for the specified employee.");

        if (await repository.HasActiveLeaveOfTypeAsync(command.EmployeeId, command.LeaveType, ct))
            throw new InvalidOperationException("An active leave request of this type already exists.");

        if (await repository.HasOverlappingLeaveAsync(command.EmployeeId, command.FromDate, command.ToDate, ct))
            throw new InvalidOperationException("This leave request overlaps with an existing request.");

        // Resolve the designated approver from the employee's record
        var employee          = await employees.GetByIdAsync(command.EmployeeId, ct);
        var designatedManager = employee?.ManagerId;

        if (command.LeaveType == LeaveType.Maternity && employee?.Gender != "Female")
            throw new InvalidOperationException("Maternity leave is only available for female employees.");

        if (command.LeaveType == LeaveType.Paternity && employee?.Gender != "Male")
            throw new InvalidOperationException("Paternity leave is only available for male employees.");

        var today        = clock.Today();
        var leaveRequest = LeaveRequest.Submit(
            command.EmployeeId,
            command.LeaveType,
            command.FromDate,
            command.ToDate,
            balance,
            today,
            designatedManager);

        await repository.AddAsync(leaveRequest, ct);

        // Top-of-chain employees (no manager) skip the manager approval stage
        if (!designatedManager.HasValue)
            leaveRequest.ApproveByManager(command.EmployeeId, "Auto-approved: no manager in hierarchy");

        await outbox.SaveAsync(leaveRequest.DomainEvents, ct);
        await repository.SaveChangesAsync(ct);

        return leaveRequest.Id;
    }
}
