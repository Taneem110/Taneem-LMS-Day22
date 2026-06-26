using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Infrastructure.Persistence;
using LeaveManagement.Shared.Infrastructure;
using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Tests.Integration;

// Stub: returns a fixed managerId so submit always has a designated approver
file class StubEmployeeRepository(Guid managerId) : IEmployeeRepository
{
    public Task<Employee?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult<Employee?>(new Employee { Id = id, ManagerId = managerId });
    public Task<List<Employee>> ListAllAsync(CancellationToken ct = default) =>
        Task.FromResult(new List<Employee>());
}

public class ApprovalFlowTests : IDisposable
{
    private readonly LeaveDbContext _leaveDb;
    private readonly SharedDbContext _sharedDb;
    private readonly EfLeaveRepository _repository;
    private readonly EfOutbox _outbox;

    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid ManagerId  = Guid.NewGuid();
    private static readonly Guid HrId       = Guid.NewGuid();

    private static readonly DateOnly FakeToday = new(2026, 6, 8);   // Monday
    private static readonly DateOnly From      = new(2026, 6, 15);  // next Monday (+7 days notice)
    private static readonly DateOnly To        = new(2026, 6, 19);  // Friday

    public ApprovalFlowTests()
    {
        var dbName = Guid.NewGuid().ToString();

        var leaveOpts = new DbContextOptionsBuilder<LeaveDbContext>()
            .UseInMemoryDatabase($"{dbName}-leave")
            .Options;

        var sharedOpts = new DbContextOptionsBuilder<SharedDbContext>()
            .UseInMemoryDatabase($"{dbName}-shared")
            .Options;

        _leaveDb  = new LeaveDbContext(leaveOpts);
        _sharedDb = new SharedDbContext(sharedOpts);

        _repository = new EfLeaveRepository(_leaveDb);

        var sp = new ServiceCollection()
            .AddSingleton(_sharedDb)
            .BuildServiceProvider();
        _outbox = new EfOutbox(sp);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task SeedBalanceAsync(int days = 20)
    {
        _leaveDb.LeaveBalances.Add(new LeaveBalance(EmployeeId, LeaveType.Annual, days));
        await _leaveDb.SaveChangesAsync();
    }

    private async Task<Guid> SubmitAsync()
    {
        var handler = new SubmitLeaveCommandHandler(_repository, _outbox, new FakeClock(FakeToday), new StubEmployeeRepository(ManagerId));
        return await handler.HandleAsync(
            new SubmitLeaveCommand(EmployeeId, LeaveType.Annual, From, To));
    }

    private async Task<Guid> SubmitAndManagerApproveAsync()
    {
        var id = await SubmitAsync();
        var handler = new ApproveByManagerCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByManagerCommand(id, ManagerId, "looks good"));
        return id;
    }

    private async Task<Guid> FullApproveAsync()
    {
        var id = await SubmitAndManagerApproveAsync();
        var handler = new ApproveByHrCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByHrCommand(id, HrId, "approved"));
        return id;
    }

    // ── Manager approval ──────────────────────────────────────────────────────

    [Fact]
    public async Task ApproveByManager_changes_status_to_ManagerApproved()
    {
        await SeedBalanceAsync();
        var id = await SubmitAsync();

        var handler = new ApproveByManagerCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByManagerCommand(id, ManagerId, "looks good"));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.ManagerApproved, request!.Status);
    }

    [Fact]
    public async Task ApproveByManager_saves_event_to_outbox()
    {
        await SeedBalanceAsync();
        var id = await SubmitAsync();

        var handler = new ApproveByManagerCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByManagerCommand(id, ManagerId, "approved"));

        var hasEvent = await _sharedDb.OutboxMessages
            .AnyAsync(m => m.EventType == "ManagerApproved");
        Assert.True(hasEvent);
    }

    // ── HR approval ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ApproveByHr_changes_status_to_HrApproved()
    {
        await SeedBalanceAsync();
        var id = await SubmitAndManagerApproveAsync();

        var handler = new ApproveByHrCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByHrCommand(id, HrId, "approved"));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.HrApproved, request!.Status);
    }

    [Fact]
    public async Task ApproveByHr_deducts_balance()
    {
        await SeedBalanceAsync(days: 20);
        var id = await SubmitAndManagerApproveAsync();

        var handler = new ApproveByHrCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new ApproveByHrCommand(id, HrId, "approved"));

        var request  = await _leaveDb.LeaveRequests.FindAsync(id);
        var balance  = await _leaveDb.LeaveBalances.FindAsync(EmployeeId, LeaveType.Annual);
        Assert.Equal(20 - request!.TotalDays, balance!.AvailableDays);
    }

    // ── Rejection ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task RejectByManager_changes_status_to_ManagerRejected()
    {
        await SeedBalanceAsync();
        var id = await SubmitAsync();

        var handler = new RejectByManagerCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new RejectByManagerCommand(id, ManagerId, "not approved"));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.ManagerRejected, request!.Status);
    }

    [Fact]
    public async Task RejectByHr_changes_status_to_HrRejected()
    {
        await SeedBalanceAsync();
        var id = await SubmitAndManagerApproveAsync();

        var handler = new RejectByHrCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new RejectByHrCommand(id, HrId, "not approved"));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.HrRejected, request!.Status);
    }

    [Fact]
    public async Task RejectByManager_throws_when_reason_is_empty()
    {
        await SeedBalanceAsync();
        var id = await SubmitAsync();

        var handler = new RejectByManagerCommandHandler(_repository, _outbox);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new RejectByManagerCommand(id, ManagerId, "")));
    }

    // ── Withdrawal ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Withdraw_changes_status_to_Withdrawn()
    {
        await SeedBalanceAsync();
        var id = await SubmitAsync();

        var handler = new WithdrawLeaveCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new WithdrawLeaveCommand(id));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.Withdrawn, request!.Status);
    }

    [Fact]
    public async Task Withdraw_does_not_change_balance()
    {
        await SeedBalanceAsync(days: 20);
        var id = await SubmitAsync();

        var handler = new WithdrawLeaveCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new WithdrawLeaveCommand(id));

        var balance = await _leaveDb.LeaveBalances.FindAsync(EmployeeId, LeaveType.Annual);
        Assert.Equal(20, balance!.AvailableDays);
    }

    // ── Cancellation ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Cancel_changes_status_to_Cancelled()
    {
        await SeedBalanceAsync();
        var id = await FullApproveAsync();

        var handler = new CancelLeaveCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new CancelLeaveCommand(id, FakeToday));

        var request = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.Equal(LeaveStatus.Cancelled, request!.Status);
    }

    [Fact]
    public async Task Cancel_restores_balance()
    {
        await SeedBalanceAsync(days: 20);
        var id = await FullApproveAsync();

        var requestBeforeCancel = await _leaveDb.LeaveRequests.FindAsync(id);
        var totalDays = requestBeforeCancel!.TotalDays;

        var handler = new CancelLeaveCommandHandler(_repository, _outbox);
        await handler.HandleAsync(new CancelLeaveCommand(id, FakeToday));

        var balance = await _leaveDb.LeaveBalances.FindAsync(EmployeeId, LeaveType.Annual);
        Assert.Equal(20, balance!.AvailableDays);   // deducted then restored = back to 20
    }

    // ── Cleanup ───────────────────────────────────────────────────────────────

    public void Dispose()
    {
        _leaveDb.Dispose();
        _sharedDb.Dispose();
    }
}
