using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Application.Queries;
using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Infrastructure.Persistence;
using LeaveManagement.Shared.Infrastructure;
using LeaveManagement.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeaveManagement.Tests.Integration;

public class EfLeaveRepositoryTests : IDisposable
{
    private readonly LeaveDbContext _leaveDb;
    private readonly SharedDbContext _sharedDb;
    private readonly EfLeaveRepository _repository;
    private readonly EfOutbox _outbox;

    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid ManagerId  = Guid.NewGuid();
    // FakeClock lets us pin "today" to a known Monday, so From/To are always valid weekdays
    private static readonly DateOnly FakeToday = new(2026, 6, 8);   // Monday
    private static readonly DateOnly From      = new(2026, 6, 15);  // next Monday (+7 days notice)
    private static readonly DateOnly To        = new(2026, 6, 19);  // Friday

    public EfLeaveRepositoryTests()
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

    private async Task SeedBalanceAsync(LeaveType type = LeaveType.Annual, int days = 20)
    {
        _leaveDb.LeaveBalances.Add(new LeaveBalance(EmployeeId, type, days));
        await _leaveDb.SaveChangesAsync();
    }

    private async Task<Guid> SubmitAsync(DateOnly? from = null, DateOnly? to = null, LeaveType type = LeaveType.Annual)
    {
        var handler = new SubmitLeaveCommandHandler(_repository, _outbox, new FakeClock(FakeToday), new StubEmployeeRepository(ManagerId));
        return await handler.HandleAsync(
            new SubmitLeaveCommand(EmployeeId, type, from ?? From, to ?? To));
    }

    // ── Submit ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Submit_saves_request_with_submitted_status()
    {
        await SeedBalanceAsync();

        var id = await SubmitAsync();

        var saved = await _leaveDb.LeaveRequests.FindAsync(id);
        Assert.NotNull(saved);
        Assert.Equal(LeaveStatus.Submitted, saved.Status);
        Assert.Equal(EmployeeId, saved.EmployeeId);
    }

    [Fact]
    public async Task Submit_saves_event_to_outbox()
    {
        await SeedBalanceAsync();

        await SubmitAsync();

        var messages = await _sharedDb.OutboxMessages.ToListAsync();
        Assert.Single(messages);
        Assert.Equal("LeaveSubmitted", messages[0].EventType);
    }

    [Fact]
    public async Task Submit_throws_when_balance_not_found()
    {
        var handler = new SubmitLeaveCommandHandler(_repository, _outbox, new FakeClock(FakeToday), new StubEmployeeRepository(ManagerId));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SubmitLeaveCommand(EmployeeId, LeaveType.Annual, From, To)));
    }

    [Fact]
    public async Task Submit_throws_when_overlapping_request_exists()
    {
        // Sick leave on same dates as an existing Annual leave — blocked by overlap check
        await SeedBalanceAsync(LeaveType.Annual, 20);
        await SeedBalanceAsync(LeaveType.Sick, 10);
        await SubmitAsync(From, To, LeaveType.Annual);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => SubmitAsync(From, To, LeaveType.Sick));
    }

    [Fact]
    public async Task Submit_throws_when_active_request_exists_for_same_type()
    {
        await SeedBalanceAsync(days: 40);
        await SubmitAsync(From, To);

        // Non-overlapping dates but same type — blocked by active-type check
        var nextMonth = new DateOnly(2026, 7, 7); // Tuesday, 29+ days notice
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => SubmitAsync(nextMonth, nextMonth.AddDays(3)));
    }

    // ── Status filter ─────────────────────────────────────────────────────────

    [Fact]
    public async Task ListByEmployee_returns_all_when_no_filter()
    {
        // Use different types so active-type rule doesn't block the second submit
        await SeedBalanceAsync(LeaveType.Annual, 20);
        await SeedBalanceAsync(LeaveType.Sick, 10);
        await SubmitAsync(From, From.AddDays(2), LeaveType.Annual);
        await SubmitAsync(From.AddDays(7), From.AddDays(9), LeaveType.Sick);

        var handler = new GetLeaveRequestsQueryHandler(_repository);
        var results = await handler.HandleAsync(new GetLeaveRequestsQuery(EmployeeId));

        Assert.Equal(2, results.Count);
    }

    [Fact]
    public async Task ListByEmployee_filters_by_status()
    {
        await SeedBalanceAsync(days: 40);
        await SubmitAsync(From, From.AddDays(2));

        var handler = new GetLeaveRequestsQueryHandler(_repository);

        var submitted = await handler.HandleAsync(
            new GetLeaveRequestsQuery(EmployeeId, LeaveStatus.Submitted));
        Assert.Single(submitted);

        var approved = await handler.HandleAsync(
            new GetLeaveRequestsQuery(EmployeeId, LeaveStatus.HrApproved));
        Assert.Empty(approved);
    }

    // ── Balance ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetBalance_returns_correct_balance()
    {
        await SeedBalanceAsync(LeaveType.Annual, 20);
        await SeedBalanceAsync(LeaveType.Sick, 10);

        var handler = new GetLeaveBalancesQueryHandler(_repository);
        var balances = await handler.HandleAsync(new GetLeaveBalancesQuery(EmployeeId));

        Assert.Equal(2, balances.Count);
        Assert.Contains(balances, b => b.LeaveType == LeaveType.Annual && b.AvailableDays == 20);
        Assert.Contains(balances, b => b.LeaveType == LeaveType.Sick && b.AvailableDays == 10);
    }

    [Fact]
    public async Task GetBalance_returns_empty_for_unknown_employee()
    {
        var handler = new GetLeaveBalancesQueryHandler(_repository);
        var balances = await handler.HandleAsync(new GetLeaveBalancesQuery(Guid.NewGuid()));

        Assert.Empty(balances);
    }

    // ── Overlap check ─────────────────────────────────────────────────────────

    [Fact]
    public async Task HasOverlap_returns_true_for_overlapping_dates()
    {
        await SeedBalanceAsync();
        await SubmitAsync(From, From.AddDays(4));

        var hasOverlap = await _repository.HasOverlappingLeaveAsync(
            EmployeeId, From.AddDays(2), From.AddDays(6));

        Assert.True(hasOverlap);
    }

    [Fact]
    public async Task HasOverlap_returns_false_for_non_overlapping_dates()
    {
        await SeedBalanceAsync();
        await SubmitAsync(From, From.AddDays(4));

        var hasOverlap = await _repository.HasOverlappingLeaveAsync(
            EmployeeId, From.AddDays(10), From.AddDays(14));

        Assert.False(hasOverlap);
    }

    // ── Cleanup ───────────────────────────────────────────────────────────────

    public void Dispose()
    {
        _leaveDb.Dispose();
        _sharedDb.Dispose();
    }
}

file class StubEmployeeRepository(Guid managerId) : IEmployeeRepository
{
    public Task<Employee?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult<Employee?>(new Employee { Id = id, ManagerId = managerId });
    public Task<List<Employee>> ListAllAsync(CancellationToken ct = default) =>
        Task.FromResult(new List<Employee>());
}
