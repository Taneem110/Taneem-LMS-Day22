using LeaveManagement.Shared.Domain;

namespace LeaveManagement.Notifications.Application.EventHandlers;

public class HrApprovedNotificationHandler(INotificationService notifications)
{
    public Task HandleAsync(Guid leaveRequestId, Guid employeeId, CancellationToken ct = default)
    => notifications.SendAsync(employeeId, $"Your leave request {leaveRequestId} has been fully approved by HR.", ct);

}
