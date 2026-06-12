namespace LeaveManagement.Leave.Domain;

public class LeaveBalance
{
    public Guid EmployeeId { get; private set; }
    public LeaveType LeaveType { get; private set; }
    public int AvailableDays { get; private set; }

    private LeaveBalance() { }

    public LeaveBalance(Guid employeeId, LeaveType leaveType, int totalDays)
    {
        EmployeeId = employeeId;
        LeaveType = leaveType;
        AvailableDays = totalDays;
    }

    public void Deduct(int days) => AvailableDays -= days;
    public void Restore(int days) => AvailableDays += days;
}
