using LeaveManagement.Leave.Domain;

namespace LeaveManagement.Leave.Application.Interfaces;

public interface ILeaveRepository
{
    Task<LeaveRequest?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<LeaveBalance?> GetBalanceAsync(Guid employeeId, LeaveType leaveType, CancellationToken ct = default);
    Task AddAsync(LeaveRequest request, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListByEmployeeAsync(Guid employeeId, LeaveStatus? status = null, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListByStatusAsync(LeaveStatus status, CancellationToken ct = default);
    Task<List<LeaveRequest>> ListAllAsync(LeaveStatus? status = null, CancellationToken ct = default);
    Task<(List<LeaveRequest> Items, int Total)> ListByStatusPagedAsync(LeaveStatus status, int page, int pageSize, Guid? managerId = null, CancellationToken ct = default);
    Task<(List<LeaveRequest> Items, int Total)> ListAllPagedAsync(LeaveStatus? status, int page, int pageSize, string? employeeName = null, CancellationToken ct = default);
    Task<bool> HasOverlappingLeaveAsync(Guid employeeId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<bool> HasActiveLeaveOfTypeAsync(Guid employeeId, LeaveType leaveType, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task<List<LeaveBalance>> ListBalancesAsync(Guid employeeId, CancellationToken ct = default);

}
