using LeaveManagement.Leave.Domain;
using Microsoft.AspNetCore.Mvc;
using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Queries;

namespace LeaveManagement.Api.Endpoints;

public static class LeaveEndpoints
{
    public static void MapLeaveEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/v1/leaves").WithTags("Leave").RequireAuthorization();

        g.MapPost("/", async ([FromBody] SubmitLeaveRequest req, [FromServices] SubmitLeaveCommandHandler handler) =>
        {
            var id = await handler.HandleAsync(new SubmitLeaveCommand(
                req.EmployeeId, req.LeaveType, req.FromDate, req.ToDate));
            return Results.Ok(id);
        });

        g.MapGet("/{employeeId:guid}", async (Guid employeeId, [FromQuery] string? status, [FromServices] GetLeaveRequestsQueryHandler handler) =>
        {
            LeaveStatus? parsedStatus = null;
            if (status is not null)
            {
                if (!Enum.TryParse<LeaveStatus>(status, ignoreCase: true, out var s))
                {
                    var valid = string.Join(", ", Enum.GetNames<LeaveStatus>());
                    return Results.Problem(
                        detail: $"'{status}' is not a valid status. Valid values: {valid}.",
                        statusCode: 400,
                        title: "Invalid Query Parameter");
                }
                parsedStatus = s;
            }
            var result = await handler.HandleAsync(new GetLeaveRequestsQuery(employeeId, parsedStatus));
            return Results.Ok(result);
        });


        g.MapGet("/{id:guid}/detail", async (Guid id, [FromServices] GetLeaveRequestByIdQueryHandler handler) =>
        {
            var result = await handler.HandleAsync(new GetLeaveRequestByIdQuery(id));
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        g.MapGet("/{employeeId:guid}/balance", async (Guid employeeId, [FromServices] GetLeaveBalancesQueryHandler handler) =>
        {
            var result = await handler.HandleAsync(new GetLeaveBalancesQuery(employeeId));
            return Results.Ok(result);
        });


        g.MapPatch("/{id:guid}/manager-approve", async (Guid id, [FromBody] ManagerApproveRequest req, [FromServices] ApproveByManagerCommandHandler handler) =>
        {
            await handler.HandleAsync(new ApproveByManagerCommand(id, req.ManagerId, req.Comment));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/manager-reject", async (Guid id, [FromBody] ManagerRejectRequest req, [FromServices] RejectByManagerCommandHandler handler) =>
        {
            await handler.HandleAsync(new RejectByManagerCommand(id, req.ManagerId, req.Reason));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/hr-approve", async (Guid id, [FromBody] HrApproveRequest req, [FromServices] ApproveByHrCommandHandler handler) =>
        {
            await handler.HandleAsync(new ApproveByHrCommand(id, req.HrId, req.Comment));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/hr-reject", async (Guid id, [FromBody] HrRejectRequest req, [FromServices] RejectByHrCommandHandler handler) =>
        {
            await handler.HandleAsync(new RejectByHrCommand(id, req.HrId, req.Reason));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/withdraw", async (Guid id, [FromServices] WithdrawLeaveCommandHandler handler) =>
        {
            await handler.HandleAsync(new WithdrawLeaveCommand(id));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/cancel", async (Guid id, [FromBody] CancelRequest req, [FromServices] CancelLeaveCommandHandler handler) =>
        {
            await handler.HandleAsync(new CancelLeaveCommand(id, req.CancelledOn));
            return Results.NoContent();
        });
    }
}

public record ManagerApproveRequest(Guid ManagerId, string Comment);
public record HrApproveRequest(Guid HrId, string Comment);
public record ManagerRejectRequest(Guid ManagerId, string Reason);
public record HrRejectRequest(Guid HrId, string Reason);
public record SubmitLeaveRequest(Guid EmployeeId, LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);
public record CancelRequest(DateOnly CancelledOn);


