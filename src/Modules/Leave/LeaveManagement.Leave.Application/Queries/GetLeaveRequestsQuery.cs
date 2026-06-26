using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;

namespace LeaveManagement.Leave.Application.Queries;

public record GetLeaveRequestsQuery(Guid EmployeeId, LeaveStatus? StatusFilter = null);

public record LeaveRequestSummary(Guid Id, Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate, int TotalDays, LeaveStatus Status, string? RejectionReason = null);

public class GetLeaveRequestsQueryHandler(ILeaveRepository repository)
{
    public async Task<List<LeaveRequestSummary>> HandleAsync(GetLeaveRequestsQuery query, CancellationToken ct = default)
    {
        var requests = await repository.ListByEmployeeAsync(query.EmployeeId, query.StatusFilter, ct);

        return requests.Select(r => new LeaveRequestSummary(
            r.Id,
            r.EmployeeId,
            r.LeaveType,
            r.FromDate,
            r.ToDate,
            r.TotalDays,
            r.Status,
            r.RejectionReason
        )).ToList();
    }
}
