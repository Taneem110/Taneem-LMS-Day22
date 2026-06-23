using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Tests.Integration;

public sealed class FakeClock(DateOnly today) : IClock
{
    public DateOnly Today() => today;
}
