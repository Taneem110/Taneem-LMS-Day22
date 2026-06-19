using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeaveManagement.Approval.Infrastructure.Persistence;

public class ApprovalDbContextFactory : IDesignTimeDbContextFactory<ApprovalDbContext>
{
    public ApprovalDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApprovalDbContext>()
            .UseSqlServer("Server=.;Database=LeaveManagement;Trusted_Connection=True;")
            .Options;
        return new ApprovalDbContext(options);
    }
}
