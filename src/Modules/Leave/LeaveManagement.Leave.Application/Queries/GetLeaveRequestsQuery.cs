using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Application.Interfaces;

namespace LeaveManagement.Leave.Application.Queries;

public record GetLeaveRequestsQuery(Guid EmployeeId, LeaveStatus? StatusFilter = null);

public record LeaveRequestSummary(Guid Id, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate, int TotalDays, LeaveStatus Status);

public class GetLeaveRequestsQueryHandler(ILeaveRepository repository)
{
    public Task<List<LeaveRequestSummary>> HandleAsync(GetLeaveRequestsQuery query, CancellationToken ct = default)
        => throw new NotImplementedException();
}
