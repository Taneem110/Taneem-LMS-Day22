using LeaveManagement.Approval.Application.Interfaces;

namespace LeaveManagement.Approval.Application.EventHandlers;

public class ManagerApprovedHandler(IApprovalRepository repository)
{
    public Task HandleAsync(Guid leaveRequestId, Guid managerId, CancellationToken ct = default)
        => throw new NotImplementedException();
}
