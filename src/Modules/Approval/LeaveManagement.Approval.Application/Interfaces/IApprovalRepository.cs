using LeaveManagement.Approval.Domain;

namespace LeaveManagement.Approval.Application.Interfaces;

public interface IApprovalRepository
{
    Task AddAsync(ApprovalStep step, CancellationToken ct = default);
    Task<List<ApprovalStep>> GetByLeaveRequestAsync(Guid leaveRequestId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
