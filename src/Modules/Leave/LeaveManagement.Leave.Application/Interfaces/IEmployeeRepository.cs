using LeaveManagement.Leave.Domain;

namespace LeaveManagement.Leave.Application.Interfaces;

public interface IEmployeeRepository
{
    Task<Employee?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Employee>> ListAllAsync(CancellationToken ct = default);
}
