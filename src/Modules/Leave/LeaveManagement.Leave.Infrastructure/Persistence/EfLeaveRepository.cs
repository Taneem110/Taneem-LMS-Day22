using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class EfLeaveRepository(LeaveDbContext db) : ILeaveRepository
{
    public async Task<LeaveRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.LeaveRequests.FindAsync([id], ct);

    public async Task<LeaveBalance?> GetBalanceAsync(Guid employeeId, LeaveType leaveType, CancellationToken ct = default)
        => await db.LeaveBalances.FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveType == leaveType, ct);
    public async Task AddAsync(LeaveRequest request, CancellationToken ct = default)
        => await db.LeaveRequests.AddAsync(request, ct);

    public async Task<List<LeaveRequest>> ListByEmployeeAsync(Guid employeeId, LeaveStatus? status = null, CancellationToken ct = default)
        => await db.LeaveRequests
            .Where(r => r.EmployeeId == employeeId && (status == null || r.Status == status))
            .ToListAsync(ct);

    public async  Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}
