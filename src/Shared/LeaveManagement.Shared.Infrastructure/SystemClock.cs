using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Shared.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);
}
