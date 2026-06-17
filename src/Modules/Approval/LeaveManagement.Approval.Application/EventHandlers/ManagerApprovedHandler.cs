using LeaveManagement.Approval.Domain;
using LeaveManagement.Approval.Application.Interfaces;

namespace LeaveManagement.Approval.Application.EventHandlers;

public class ManagerApprovedHandler(IApprovalRepository repository)
{
    public async Task HandleAsync(Guid leaveRequestId, Guid managerId, ApprovalDecision decision, string? comment, CancellationToken ct = default)
    {
        var step = ApprovalStep.Record(leaveRequestId, managerId, ApprovalStepType.Manager, decision, comment);
        await repository.AddAsync(step, ct);
        await repository.SaveChangesAsync(ct);
    }
}
