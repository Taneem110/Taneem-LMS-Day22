using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class EfLeaveRepository(LeaveDbContext db) : ILeaveRepository
{
    public Task<LeaveRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task<LeaveBalance?> GetBalanceAsync(Guid employeeId, LeaveType leaveType, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task AddAsync(LeaveRequest request, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task<List<LeaveRequest>> ListByEmployeeAsync(Guid employeeId, LeaveStatus? status = null, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task SaveChangesAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
}
