using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Domain.Events;

namespace LeaveManagement.Tests.Unit;

public class LeaveRequestTests
{
    private static LeaveBalance Balance(int days = 15) =>
        new LeaveBalance(Guid.NewGuid(), LeaveType.Annual, days);

    // Fixed Monday chosen so Today+1=Tuesday, Today+2=Wednesday (weekdays),
    // Start()=Jan 12 is 7 days out (clears notice period), End()=Jan 16 is Friday.
    // Using a real clock would break tests on Thursdays/Fridays (weekend end-date guard).
    private static readonly DateOnly Today = new(2026, 1, 5);

    private static DateOnly Start() => new DateOnly(2026, 1, 12); // Monday, 7 days out
    private static DateOnly End()   => new DateOnly(2026, 1, 16); // Friday (5 working days)

    // --- Submit guards ---

    [Fact]
    public void Submit_PastStartDate_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                Today.AddDays(-1), End(), Balance(), Today));

    [Fact]
    public void Submit_EndBeforeStart_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, End(), Start(), Balance(), Today));

    [Fact]
    public void Submit_InsufficientBalance_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(days: 0), Today));

    [Fact]
    public void Submit_WithinNoticePeriod_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                Today.AddDays(1), Today.AddDays(5), Balance(), Today));

    [Fact]
    public void Submit_ExceedsMaxConsecutiveDays_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                Start(), Start().AddDays(LeaveRequest.MaxConsecutiveCalendarDays), Balance(days: 100), Today));

    [Fact]
    public void Submit_StartOnSaturday_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                Start().AddDays(-2), End(), Balance(), Today)); // Saturday 2026-01-10

    [Fact]
    public void Submit_EndOnSunday_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                Start(), Start().AddDays(6), Balance(), Today)); // Sunday 2026-01-18

    [Fact]
    public void Submit_Valid_RaisesLeaveSubmittedEvent()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        Assert.Single(req.DomainEvents);
        Assert.IsType<LeaveSubmitted>(req.DomainEvents[0]);
    }

    [Fact]
    public void Submit_WeekendDaysNotCountedInBalance()
    {
        // Mon to Fri+1week = 12 calendar days, 10 working days (2 weekends skipped)
        var mon = Start();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, mon, mon.AddDays(11), Balance(days: 10), Today);
        // Mon+11 = Friday of week 3 = 10 working days, 2 weekends skipped
        Assert.Equal(10, req.TotalDays);
    }

    // --- Manager approval ---

    [Fact]
    public void ApproveByManager_FromSubmitted_SetsStatus()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        req.ClearDomainEvents();
        req.ApproveByManager(Guid.NewGuid(), "OK");
        Assert.Equal(LeaveStatus.ManagerApproved, req.Status);
        Assert.Single(req.DomainEvents);
    }

    [Fact]
    public void ApproveByManager_WhenAlreadyApproved_Throws()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        Assert.Throws<InvalidOperationException>(() => req.ApproveByManager(Guid.NewGuid(), "again"));
    }

    [Fact]
    public void RejectByManager_EmptyReason_Throws()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        Assert.Throws<InvalidOperationException>(() => req.RejectByManager(Guid.NewGuid(), ""));
    }

    [Fact]
    public void RejectByManager_WithReason_SetsStatus()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        req.RejectByManager(Guid.NewGuid(), "Busy period");
        Assert.Equal(LeaveStatus.ManagerRejected, req.Status);
    }

    // --- HR approval ---

    [Fact]
    public void ApproveByHr_WithoutManagerApproval_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), balance, Today);
        Assert.Throws<InvalidOperationException>(() => req.ApproveByHr(Guid.NewGuid(), "OK", balance));
    }

    [Fact]
    public void ApproveByHr_DeductsBalance()
    {
        var employeeId = Guid.NewGuid();
        var balance = new LeaveBalance(employeeId, LeaveType.Annual, 15);
        var req = LeaveRequest.Submit(employeeId, LeaveType.Annual, Start(), End(), balance, Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        var days = req.TotalDays; // 5 working days (Mon–Fri)
        req.ApproveByHr(Guid.NewGuid(), "Final OK", balance);
        Assert.Equal(LeaveStatus.HrApproved, req.Status);
        Assert.Equal(15 - days, balance.AvailableDays);
    }

    // --- Withdraw ---

    [Fact]
    public void Withdraw_FromSubmitted_Succeeds()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        req.Withdraw();
        Assert.Equal(LeaveStatus.Withdrawn, req.Status);
    }

    [Fact]
    public void Withdraw_FromManagerApproved_Succeeds()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), Balance(), Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.Withdraw();
        Assert.Equal(LeaveStatus.Withdrawn, req.Status);
    }

    [Fact]
    public void Withdraw_FromHrApproved_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), balance, Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.ApproveByHr(Guid.NewGuid(), "Final", balance);
        Assert.Throws<InvalidOperationException>(() => req.Withdraw());
    }

    // --- Cancel ---

    [Fact]
    public void Cancel_RestoresBalance()
    {
        var employeeId = Guid.NewGuid();
        var balance = new LeaveBalance(employeeId, LeaveType.Annual, 15);
        var req = LeaveRequest.Submit(employeeId, LeaveType.Annual, Start(), End(), balance, Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.ApproveByHr(Guid.NewGuid(), "Final", balance);
        req.Cancel(Today, balance);
        Assert.Equal(LeaveStatus.Cancelled, req.Status);
        Assert.Equal(15, balance.AvailableDays);
    }

    [Fact]
    public void Cancel_AfterLeaveStarts_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Start(), End(), balance, Today);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.ApproveByHr(Guid.NewGuid(), "Final", balance);
        Assert.Throws<InvalidOperationException>(() => req.Cancel(Start(), balance));
    }

    // --- Leave type rules ---

    [Fact]
    public void Submit_Sick_WithinNoticePeriod_Succeeds()
    {
        // Today+1 = Tuesday, Today+2 = Wednesday — both weekdays, inside 3-day window.
        // Sick leave skips the notice period check so this must succeed.
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Sick, 10);
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Sick,
            Today.AddDays(1), Today.AddDays(2), balance, Today);
        Assert.Equal(LeaveStatus.Submitted, req.Status);
    }

    [Fact]
    public void Submit_Casual_ExceedsMaxDays_Throws()
    {
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Casual, 10);
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Casual,
                Start(), Start().AddDays(LeaveRequest.MaxCasualCalendarDays), balance, Today));
    }

    [Fact]
    public void Submit_Casual_WithinMaxDays_Succeeds()
    {
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Casual, 10);
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Casual,
            Start(), Start().AddDays(1), balance, Today);
        Assert.Equal(LeaveStatus.Submitted, req.Status);
    }

    [Fact]
    public void Submit_Maternity_UsesCalendarDays()
    {
        // Mon to Mon+6 = 7 calendar days (includes weekend)
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Maternity, 90);
        var from = Start();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Maternity,
            from, from.AddDays(6), balance, Today);
        Assert.Equal(7, req.TotalDays);
    }

    [Fact]
    public void Submit_Maternity_NoNoticeRequired_Succeeds()
    {
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Maternity, 90);
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Maternity,
            Today.AddDays(1), Today.AddDays(7), balance, Today);
        Assert.Equal(LeaveStatus.Submitted, req.Status);
    }

    [Fact]
    public void Submit_Unpaid_NullBalance_Succeeds()
    {
        // Unpaid leave has no balance row — null is allowed
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Unpaid,
            Start(), End(), null, Today);
        Assert.Equal(LeaveStatus.Submitted, req.Status);
    }

    [Fact]
    public void Submit_Paternity_UsesCalendarDays()
    {
        var balance = new LeaveBalance(Guid.NewGuid(), LeaveType.Paternity, 7);
        var from = Start();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Paternity,
            from, from.AddDays(4), balance, Today);
        Assert.Equal(5, req.TotalDays);
    }
}
