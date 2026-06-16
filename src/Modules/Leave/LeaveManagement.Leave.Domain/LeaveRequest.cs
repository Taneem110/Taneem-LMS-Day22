using LeaveManagement.Leave.Domain.Events;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Domain;

public class LeaveRequest : AggregateRoot
{
    public Guid Id { get; private set; }
    public Guid EmployeeId { get; private set; }
    public LeaveType LeaveType { get; private set; }
    public DateOnly FromDate { get; private set; }
    public DateOnly ToDate { get; private set; }
    public LeaveStatus Status { get; private set; }
    public int TotalDays => ToDate.DayNumber - FromDate.DayNumber + 1;

    private LeaveRequest() { }

    public static LeaveRequest Submit(Guid employeeId, LeaveType leaveType, DateOnly fromDate, DateOnly toDate, LeaveBalance balance)
    {
        
        if (fromDate > toDate) 
            throw new InvalidOperationException("FromDate must be on or before ToDate.");
        
        int days = toDate.DayNumber - fromDate.DayNumber + 1;

        if (balance.AvailableDays < days)
            throw new InvalidOperationException("Insufficient leave balance.");

        var leaveRequest = new LeaveRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            LeaveType = leaveType,
            FromDate = fromDate,
            ToDate = toDate,
            Status = LeaveStatus.Submitted
        };

        leaveRequest.RaiseDomainEvent(new LeaveSubmitted(leaveRequest.Id, employeeId, fromDate, toDate));

        return leaveRequest;
    }

    public void ApproveByManager(Guid managerId, string comment)
    {
       if (Status != LeaveStatus.Submitted)
            throw new InvalidOperationException("Only submitted requests can be approved by manager.");

        Status = LeaveStatus.ManagerApproved;
        RaiseDomainEvent(new ManagerApproved(Id, managerId, comment));
    }

    public void RejectByManager(Guid managerId, string reason)
    {
        if (Status != LeaveStatus.Submitted)
            throw new InvalidOperationException("Only submitted requests can be rejected by manager.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Rejection reason must be provided.");

        Status = LeaveStatus.ManagerRejected;
        RaiseDomainEvent(new ManagerRejected(Id, managerId, reason));
    }

    public void ApproveByHr(Guid hrId, string comment, LeaveBalance balance)
    {
        if (Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only manager approved requests can be approved by HR.");

        balance.Deduct(TotalDays);
        Status = LeaveStatus.HrApproved;
        RaiseDomainEvent(new HrApproved(Id, hrId, comment));
    }

    public void RejectByHr(Guid hrId, string reason)
    {
        if (Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only manager approved requests can be rejected by HR.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Rejection reason must be provided.");

        Status = LeaveStatus.HrRejected;
        RaiseDomainEvent(new HrRejected(Id, hrId, reason));
    }

    public void Withdraw()
    {
        if (Status != LeaveStatus.Submitted && Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only submitted and manager approved requests can be withdrawn.");

        Status = LeaveStatus.Withdrawn;
        RaiseDomainEvent(new LeaveWithdrawn(Id, EmployeeId));
    }

    public void Cancel(DateOnly cancelledOn, LeaveBalance balance)
    {
        if (Status != LeaveStatus.HrApproved)
            throw new InvalidOperationException("Only HR approved requests can be cancelled.");

        if (cancelledOn >= FromDate )
            throw new InvalidOperationException("Cancellation date must be before the leave period.");

        balance.Restore(TotalDays);
        Status = LeaveStatus.Cancelled;
        RaiseDomainEvent(new LeaveCancelled(Id, EmployeeId, cancelledOn));
    }
}
