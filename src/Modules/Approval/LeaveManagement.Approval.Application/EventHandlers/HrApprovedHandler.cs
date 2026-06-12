using LeaveManagement.Approval.Application.Interfaces;

namespace LeaveManagement.Approval.Application.EventHandlers;

public class HrApprovedHandler(IApprovalRepository repository)
{
    public Task HandleAsync(Guid leaveRequestId, Guid hrId, CancellationToken ct = default)
        => throw new NotImplementedException();
}
