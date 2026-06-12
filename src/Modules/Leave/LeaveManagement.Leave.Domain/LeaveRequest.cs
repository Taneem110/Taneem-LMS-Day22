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
        // TODO: validate dates and balance, set status = Submitted, raise LeaveSubmitted
        throw new NotImplementedException();
    }

    public void ApproveByManager(Guid managerId, string comment)
    {
        // TODO: guard Status == Submitted, set ManagerApproved, raise ManagerApproved event
        throw new NotImplementedException();
    }

    public void RejectByManager(Guid managerId, string reason)
    {
        // TODO: guard Status == Submitted, reason not empty, raise ManagerRejected event
        throw new NotImplementedException();
    }

    public void ApproveByHr(Guid hrId, string comment, LeaveBalance balance)
    {
        // TODO: guard Status == ManagerApproved, deduct balance, raise HrApproved event
        throw new NotImplementedException();
    }

    public void RejectByHr(Guid hrId, string reason)
    {
        // TODO: guard Status == ManagerApproved, raise HrRejected event
        throw new NotImplementedException();
    }

    public void Withdraw()
    {
        // TODO: guard not yet HrApproved, raise LeaveWithdrawn event
        throw new NotImplementedException();
    }

    public void Cancel(DateOnly cancelledOn, LeaveBalance balance)
    {
        // TODO: guard Status == HrApproved and cancelledOn < FromDate, restore balance, raise LeaveCancelled
        throw new NotImplementedException();
    }
}
