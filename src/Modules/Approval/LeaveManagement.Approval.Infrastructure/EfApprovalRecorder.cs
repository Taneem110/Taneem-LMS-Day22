using LeaveManagement.Approval.Application.EventHandlers;
using LeaveManagement.Approval.Application.Interfaces;
using LeaveManagement.Approval.Domain;

namespace LeaveManagement.Approval.Infrastructure;

public class EfApprovalRecorder(ManagerApprovedHandler managerHandler, HrApprovedHandler hrHandler) : IApprovalRecorder
{
    public Task RecordManagerApprovalAsync(Guid leaveRequestId, Guid actorId, string? comment, CancellationToken ct = default)
        => managerHandler.HandleAsync(leaveRequestId, actorId, ApprovalDecision.Approved, comment, ct);

    public Task RecordHrApprovalAsync(Guid leaveRequestId, Guid actorId, string? comment, CancellationToken ct = default)
        => hrHandler.HandleAsync(leaveRequestId, actorId, ApprovalDecision.Approved, comment, ct);

    public Task RecordManagerRejectionAsync(Guid leaveRequestId, Guid actorId, string? reason, CancellationToken ct = default)
        => managerHandler.HandleAsync(leaveRequestId, actorId, ApprovalDecision.Rejected, reason, ct);

    public Task RecordHrRejectionAsync(Guid leaveRequestId, Guid actorId, string? reason, CancellationToken ct = default)
        => hrHandler.HandleAsync(leaveRequestId, actorId, ApprovalDecision.Rejected, reason, ct);
}
