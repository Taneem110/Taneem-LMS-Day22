using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveManagement.Leave.Infrastructure.Persistence;

public class EfEmployeeRepository(LeaveDbContext db) : IEmployeeRepository
{
    public async Task<Employee?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<List<Employee>> ListAllAsync(CancellationToken ct = default)
        => await db.Employees.OrderBy(e => e.Name).ToListAsync(ct);
}
