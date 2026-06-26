using LeaveManagement.Leave.Domain.Events;
using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Leave.Domain;

public class LeaveRequest : AggregateRoot
{
    public Guid  Id                  { get; private set; }
    public Guid  EmployeeId          { get; private set; }
    public Guid? DesignatedManagerId { get; private set; }
    public LeaveType   LeaveType      { get; private set; }
    public DateOnly    FromDate       { get; private set; }
    public DateOnly    ToDate         { get; private set; }
    public LeaveStatus Status         { get; private set; }
    public string?     RejectionReason { get; private set; }

    // Calendar days for Maternity/Paternity; working days for everything else.
    public int TotalDays => UsesCalendarDays(LeaveType)
        ? ToDate.DayNumber - FromDate.DayNumber + 1
        : CountWorkingDays(FromDate, ToDate);

    // Leave policy constants — easy to find and tweak.
    public const int MinimumNoticeDays          = 3;
    public const int MaxConsecutiveCalendarDays = 30;
    public const int MaxCasualCalendarDays      = 3;
    public const int MaxCommentLength           = 500;

    private LeaveRequest() { }

    public static LeaveRequest Submit(Guid employeeId, LeaveType leaveType, DateOnly fromDate, DateOnly toDate, LeaveBalance? balance, DateOnly today, Guid? designatedManagerId = null)
    {
        if (fromDate > toDate)
            throw new InvalidOperationException("FromDate must be on or before ToDate.");

        if (fromDate < today)
            throw new InvalidOperationException("Leave cannot start in the past.");

        // Sick, Casual, Maternity, Paternity don't require advance notice.
        if (RequiresNotice(leaveType) && fromDate < today.AddDays(MinimumNoticeDays))
            throw new InvalidOperationException($"Leave must be requested at least {MinimumNoticeDays} days in advance.");

        // Maternity/Paternity run on calendar days — weekend start/end is allowed.
        if (!UsesCalendarDays(leaveType))
        {
            if (fromDate.DayOfWeek == DayOfWeek.Saturday || fromDate.DayOfWeek == DayOfWeek.Sunday)
                throw new InvalidOperationException("Leave cannot start on a weekend.");

            if (toDate.DayOfWeek == DayOfWeek.Saturday || toDate.DayOfWeek == DayOfWeek.Sunday)
                throw new InvalidOperationException("Leave cannot end on a weekend.");
        }

        int calendarDays = toDate.DayNumber - fromDate.DayNumber + 1;

        // Maternity/Paternity have their own fixed pool — skip the generic 30-day cap.
        if (!UsesCalendarDays(leaveType) && calendarDays > MaxConsecutiveCalendarDays)
            throw new InvalidOperationException($"A single leave request cannot exceed {MaxConsecutiveCalendarDays} calendar days.");

        if (leaveType == LeaveType.Casual && calendarDays > MaxCasualCalendarDays)
            throw new InvalidOperationException($"Casual leave cannot exceed {MaxCasualCalendarDays} calendar days.");

        // Unpaid leave has no balance row — null means no deduction needed.
        if (balance is not null)
        {
            int daysToDeduct = UsesCalendarDays(leaveType) ? calendarDays : CountWorkingDays(fromDate, toDate);
            if (balance.AvailableDays < daysToDeduct)
                throw new InvalidOperationException("Insufficient leave balance.");
        }

        var leaveRequest = new LeaveRequest
        {
            Id                  = Guid.NewGuid(),
            EmployeeId          = employeeId,
            DesignatedManagerId = designatedManagerId,
            LeaveType           = leaveType,
            FromDate            = fromDate,
            ToDate              = toDate,
            Status              = LeaveStatus.Submitted,
        };

        leaveRequest.RaiseDomainEvent(new LeaveSubmitted(leaveRequest.Id, employeeId, fromDate, toDate));
        return leaveRequest;
    }

    public void ApproveByManager(Guid managerId, string comment)
    {
        if (Status != LeaveStatus.Submitted)
            throw new InvalidOperationException("Only submitted requests can be approved by manager.");

        if (comment.Length > MaxCommentLength)
            throw new InvalidOperationException($"Comment cannot exceed {MaxCommentLength} characters.");

        Status = LeaveStatus.ManagerApproved;
        RaiseDomainEvent(new ManagerApproved(Id, managerId, comment, EmployeeId));
    }

    public void RejectByManager(Guid managerId, string reason)
    {
        if (Status != LeaveStatus.Submitted)
            throw new InvalidOperationException("Only submitted requests can be rejected by manager.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Rejection reason must be provided.");

        if (reason.Length > MaxCommentLength)
            throw new InvalidOperationException($"Reason cannot exceed {MaxCommentLength} characters.");

        RejectionReason = reason;
        Status = LeaveStatus.ManagerRejected;
        RaiseDomainEvent(new ManagerRejected(Id, managerId, reason, EmployeeId));
    }

    public void ApproveByHr(Guid hrId, string comment, LeaveBalance? balance)
    {
        if (Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only manager approved requests can be approved by HR.");

        if (comment.Length > MaxCommentLength)
            throw new InvalidOperationException($"Comment cannot exceed {MaxCommentLength} characters.");

        balance?.Deduct(TotalDays);
        Status = LeaveStatus.HrApproved;
        RaiseDomainEvent(new HrApproved(Id, hrId, comment, EmployeeId));
    }

    public void RejectByHr(Guid hrId, string reason)
    {
        if (Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only manager approved requests can be rejected by HR.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Rejection reason must be provided.");

        if (reason.Length > MaxCommentLength)
            throw new InvalidOperationException($"Reason cannot exceed {MaxCommentLength} characters.");

        RejectionReason = reason;
        Status = LeaveStatus.HrRejected;
        RaiseDomainEvent(new HrRejected(Id, hrId, reason, EmployeeId));
    }

    public void Withdraw()
    {
        if (Status != LeaveStatus.Submitted && Status != LeaveStatus.ManagerApproved)
            throw new InvalidOperationException("Only submitted and manager approved requests can be withdrawn.");

        Status = LeaveStatus.Withdrawn;
        RaiseDomainEvent(new LeaveWithdrawn(Id, EmployeeId));
    }

    public void Cancel(DateOnly cancelledOn, LeaveBalance? balance)
    {
        if (Status != LeaveStatus.HrApproved)
            throw new InvalidOperationException("Only HR approved requests can be cancelled.");

        if (cancelledOn >= FromDate)
            throw new InvalidOperationException("Cancellation date must be before the leave period.");

        balance?.Restore(TotalDays);
        Status = LeaveStatus.Cancelled;
        RaiseDomainEvent(new LeaveCancelled(Id, EmployeeId, cancelledOn));
    }

    private static int CountWorkingDays(DateOnly from, DateOnly to)
    {
        int count = 0;
        var current = from;
        while (current <= to)
        {
            if (current.DayOfWeek != DayOfWeek.Saturday && current.DayOfWeek != DayOfWeek.Sunday)
                count++;
            current = current.AddDays(1);
        }
        return count;
    }

    private static bool RequiresNotice(LeaveType leaveType) =>
        leaveType == LeaveType.Annual || leaveType == LeaveType.Unpaid;

    private static bool UsesCalendarDays(LeaveType leaveType) =>
        leaveType == LeaveType.Maternity || leaveType == LeaveType.Paternity;
}
