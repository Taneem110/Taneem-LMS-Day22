using LeaveManagement.Approval.Domain;
using LeaveManagement.Approval.Application.Interfaces;

namespace LeaveManagement.Approval.Application.EventHandlers;

public class HrApprovedHandler(IApprovalRepository repository)
{
    public async Task HandleAsync(Guid leaveRequestId, Guid hrId, ApprovalDecision decision, string? comment, CancellationToken ct = default)
    {
        var step = ApprovalStep.Record(leaveRequestId, hrId, ApprovalStepType.HR, decision, comment);
        await repository.AddAsync(step, ct);
        await repository.SaveChangesAsync(ct);
    }
}
