using LeaveManagement.Leave.Domain;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Endpoints;

public static class LeaveEndpoints
{
    public static void MapLeaveEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/leaves").WithTags("Leave");

        g.MapPost("/", ([FromBody] SubmitLeaveRequest req) =>
            Results.StatusCode(501));

        g.MapGet("/{employeeId:guid}", (Guid employeeId) =>
            Results.StatusCode(501));

        g.MapPatch("/{id:guid}/manager-approve", (Guid id, [FromBody] ActorRequest req) =>
            Results.StatusCode(501));

        g.MapPatch("/{id:guid}/manager-reject", (Guid id, [FromBody] ActorRequest req) =>
            Results.StatusCode(501));

        g.MapPatch("/{id:guid}/hr-approve", (Guid id, [FromBody] ActorRequest req) =>
            Results.StatusCode(501));

        g.MapPatch("/{id:guid}/hr-reject", (Guid id, [FromBody] ActorRequest req) =>
            Results.StatusCode(501));

        g.MapPatch("/{id:guid}/withdraw", (Guid id) =>
            Results.StatusCode(501));

        g.MapDelete("/{id:guid}", (Guid id) =>
            Results.StatusCode(501));
    }
}

public record SubmitLeaveRequest(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);
public record ActorRequest(Guid ActorId, string Comment);
