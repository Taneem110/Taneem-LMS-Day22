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
            .OrderByDescending(r => r.FromDate)
            .ToListAsync(ct);

    public async Task<bool> HasOverlappingLeaveAsync(Guid employeeId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default)
        => await db.LeaveRequests.AnyAsync(r =>
            r.EmployeeId == employeeId
            && (r.Status == LeaveStatus.Submitted || r.Status == LeaveStatus.ManagerApproved || r.Status == LeaveStatus.HrApproved)
            && r.FromDate <= toDate
            && fromDate <= r.ToDate, ct);

    public async Task<bool> HasActiveLeaveOfTypeAsync(Guid employeeId, LeaveType leaveType, CancellationToken ct = default)
        => await db.LeaveRequests.AnyAsync(r =>
            r.EmployeeId == employeeId &&
            r.LeaveType == leaveType &&
            (r.Status == LeaveStatus.Submitted || r.Status == LeaveStatus.ManagerApproved || r.Status == LeaveStatus.HrApproved),
            ct);

    public async Task<List<LeaveRequest>> ListByStatusAsync(LeaveStatus status, CancellationToken ct = default)
        => await db.LeaveRequests.Where(r => r.Status == status).ToListAsync(ct);

    public async Task<List<LeaveRequest>> ListAllAsync(LeaveStatus? status = null, CancellationToken ct = default)
        => await db.LeaveRequests
            .Where(r => status == null || r.Status == status)
            .OrderByDescending(r => r.FromDate)
            .ToListAsync(ct);

    public async  Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);

    public async Task<List<LeaveBalance>> ListBalancesAsync(Guid employeeId, CancellationToken ct = default)
        => await db.LeaveBalances.Where(b => b.EmployeeId == employeeId).ToListAsync(ct);

    public async Task<(List<LeaveRequest> Items, int Total)> ListByStatusPagedAsync(
        LeaveStatus status, int page, int pageSize, Guid? managerId = null, CancellationToken ct = default)
    {
        var query = db.LeaveRequests.Where(r => r.Status == status);
        if (managerId.HasValue)
            query = query.Where(r => r.DesignatedManagerId == managerId.Value);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.FromDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task<(List<LeaveRequest> Items, int Total)> ListAllPagedAsync(
        LeaveStatus? status, int page, int pageSize, string? employeeName = null, CancellationToken ct = default)
    {
        var query = db.LeaveRequests.Where(r => status == null || r.Status == status);

        if (!string.IsNullOrWhiteSpace(employeeName))
        {
            // Subquery: WHERE EmployeeId IN (SELECT Id FROM employees WHERE Name LIKE '%q%')
            var matchingIds = db.Employees
                .Where(e => e.Name.Contains(employeeName))
                .Select(e => e.Id);
            query = query.Where(r => matchingIds.Contains(r.EmployeeId));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.FromDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

}
