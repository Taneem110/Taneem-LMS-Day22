using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;

namespace LeaveManagement.Leave.Application.Queries;

public record GetLeaveBalancesQuery(Guid EmployeeId);

public record LeaveBalanceSummary(LeaveType LeaveType, int AvailableDays);

public class GetLeaveBalancesQueryHandler(ILeaveRepository repository)
{
    public async Task<List<LeaveBalanceSummary>> HandleAsync(GetLeaveBalancesQuery query, CancellationToken ct = default)
    {
        var balances = await repository.ListBalancesAsync(query.EmployeeId, ct);
        return balances.Select(b => new LeaveBalanceSummary(b.LeaveType, b.AvailableDays)).ToList();
    }
}
