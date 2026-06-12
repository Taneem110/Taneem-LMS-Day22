using LeaveManagement.Leave.Domain;
using LeaveManagement.Leave.Domain.Events;

namespace LeaveManagement.Tests.Unit;

public class LeaveRequestTests
{
    private static LeaveBalance Balance(int days = 15) =>
        new LeaveBalance(Guid.NewGuid(), LeaveType.Annual, days);

    private static DateOnly Tomorrow() => DateOnly.FromDateTime(DateTime.Today.AddDays(1));
    private static DateOnly NextWeek() => DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    // --- Submit guards ---

    [Fact]
    public void Submit_PastStartDate_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual,
                DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), NextWeek(), Balance()));

    [Fact]
    public void Submit_EndBeforeStart_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, NextWeek(), Tomorrow(), Balance()));

    [Fact]
    public void Submit_InsufficientBalance_Throws() =>
        Assert.Throws<InvalidOperationException>(() =>
            LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance(days: 0)));

    [Fact]
    public void Submit_Valid_RaisesLeaveSubmittedEvent()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        Assert.Single(req.DomainEvents);
        Assert.IsType<LeaveSubmitted>(req.DomainEvents[0]);
    }

    // --- Manager approval ---

    [Fact]
    public void ApproveByManager_FromSubmitted_SetsStatus()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        req.ClearDomainEvents();
        req.ApproveByManager(Guid.NewGuid(), "OK");
        Assert.Equal(LeaveStatus.ManagerApproved, req.Status);
        Assert.Single(req.DomainEvents);
    }

    [Fact]
    public void ApproveByManager_WhenAlreadyApproved_Throws()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        req.ApproveByManager(Guid.NewGuid(), "OK");
        Assert.Throws<InvalidOperationException>(() => req.ApproveByManager(Guid.NewGuid(), "again"));
    }

    [Fact]
    public void RejectByManager_EmptyReason_Throws()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        Assert.Throws<InvalidOperationException>(() => req.RejectByManager(Guid.NewGuid(), ""));
    }

    [Fact]
    public void RejectByManager_WithReason_SetsStatus()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        req.RejectByManager(Guid.NewGuid(), "Busy period");
        Assert.Equal(LeaveStatus.ManagerRejected, req.Status);
    }

    // --- HR approval ---

    [Fact]
    public void ApproveByHr_WithoutManagerApproval_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), balance);
        Assert.Throws<InvalidOperationException>(() => req.ApproveByHr(Guid.NewGuid(), "OK", balance));
    }

    [Fact]
    public void ApproveByHr_DeductsBalance()
    {
        var employeeId = Guid.NewGuid();
        var balance = new LeaveBalance(employeeId, LeaveType.Annual, 15);
        var req = LeaveRequest.Submit(employeeId, LeaveType.Annual, Tomorrow(), NextWeek(), balance);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        var days = req.TotalDays;
        req.ApproveByHr(Guid.NewGuid(), "Final OK", balance);
        Assert.Equal(LeaveStatus.HrApproved, req.Status);
        Assert.Equal(15 - days, balance.AvailableDays);
    }

    // --- Withdraw ---

    [Fact]
    public void Withdraw_FromSubmitted_Succeeds()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        req.Withdraw();
        Assert.Equal(LeaveStatus.Withdrawn, req.Status);
    }

    [Fact]
    public void Withdraw_FromManagerApproved_Succeeds()
    {
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), Balance());
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.Withdraw();
        Assert.Equal(LeaveStatus.Withdrawn, req.Status);
    }

    [Fact]
    public void Withdraw_FromHrApproved_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), balance);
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
        var req = LeaveRequest.Submit(employeeId, LeaveType.Annual, Tomorrow(), NextWeek(), balance);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        var days = req.TotalDays;
        req.ApproveByHr(Guid.NewGuid(), "Final", balance);
        req.Cancel(DateOnly.FromDateTime(DateTime.Today), balance);
        Assert.Equal(LeaveStatus.Cancelled, req.Status);
        Assert.Equal(15, balance.AvailableDays);
    }

    [Fact]
    public void Cancel_AfterLeaveStarts_Throws()
    {
        var balance = Balance();
        var req = LeaveRequest.Submit(Guid.NewGuid(), LeaveType.Annual, Tomorrow(), NextWeek(), balance);
        req.ApproveByManager(Guid.NewGuid(), "OK");
        req.ApproveByHr(Guid.NewGuid(), "Final", balance);
        Assert.Throws<InvalidOperationException>(() => req.Cancel(NextWeek(), balance));
    }
}
