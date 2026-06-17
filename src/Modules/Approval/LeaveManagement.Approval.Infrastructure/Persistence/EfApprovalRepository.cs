using LeaveManagement.Approval.Application.Interfaces;
using LeaveManagement.Approval.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Approval.Infrastructure.Persistence;

public class EfApprovalRepository(ApprovalDbContext db) : IApprovalRepository
{
    public async Task AddAsync(ApprovalStep step, CancellationToken ct = default)
        => await db.ApprovalSteps.AddAsync(step, ct);

    public async Task<List<ApprovalStep>> GetByLeaveRequestAsync(Guid leaveRequestId, CancellationToken ct = default)
        => await db.ApprovalSteps.Where(s => s.LeaveRequestId == leaveRequestId).ToListAsync(ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}
