using LeaveManagement.Leave.Application.Interfaces;

namespace LeaveManagement.Leave.Application.Queries;

public record GetLeaveRequestByIdQuery(Guid Id);

public class GetLeaveRequestByIdQueryHandler(ILeaveRepository repository)
{
    public async Task<LeaveRequestSummary?> HandleAsync(GetLeaveRequestByIdQuery query, CancellationToken ct = default)
    {
        var request = await repository.GetByIdAsync(query.Id, ct);

        if (request is null)
            return null;

        return new LeaveRequestSummary(
            request.Id,
            request.EmployeeId,
            request.LeaveType,
            request.FromDate,
            request.ToDate,
            request.TotalDays,
            request.Status,
            request.RejectionReason);
    }
}
