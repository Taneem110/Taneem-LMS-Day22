namespace LeaveManagement.Leave.Domain;

public enum LeaveStatus
{
    Submitted, ManagerApproved, ManagerRejected,
    HrApproved, HrRejected, Withdrawn, Cancelled
}
