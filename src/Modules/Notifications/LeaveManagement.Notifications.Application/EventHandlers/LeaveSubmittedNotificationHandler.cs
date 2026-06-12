using LeaveManagement.Notifications.Application.Interfaces;

namespace LeaveManagement.Notifications.Application.EventHandlers;

public class LeaveSubmittedNotificationHandler(INotificationService notifications)
{
    public Task HandleAsync(Guid leaveRequestId, Guid employeeId, CancellationToken ct = default)
        => throw new NotImplementedException();
}
