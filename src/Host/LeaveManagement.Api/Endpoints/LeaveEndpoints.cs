using LeaveManagement.Leave.Domain;
using Microsoft.AspNetCore.Mvc;
using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Application.Queries;
using Microsoft.Identity.Web;

namespace LeaveManagement.Api.Endpoints;

public static class LeaveEndpoints
{
    public static void MapLeaveEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/v1/leaves").WithTags("Leave").RequireAuthorization("AnyAppUser");

        // ── Employee endpoints ────────────────────────────────────────────────

        g.MapPost("/", async (HttpContext ctx, [FromBody] SubmitLeaveRequest req, [FromServices] SubmitLeaveCommandHandler handler) =>
        {
            var employeeId = CallerObjectId(ctx);
            if (employeeId is null) return Results.Unauthorized();

            var id = await handler.HandleAsync(new SubmitLeaveCommand(
                employeeId.Value, req.LeaveType, req.FromDate, req.ToDate));
            return Results.Ok(id);
        });

        // Manager/HR: list all requests with a given status (managers scoped to their direct reports)
        g.MapGet("/pending", async (HttpContext ctx, [FromQuery] string status, [FromServices] ILeaveRepository repo) =>
        {
            if (!ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR")) return Results.Forbid();
            if (!Enum.TryParse<LeaveManagement.Leave.Domain.LeaveStatus>(status, ignoreCase: true, out var s))
                return Results.BadRequest($"Invalid status '{status}'.");

            var items = await repo.ListByStatusAsync(s);

            // Managers only see leaves they are designated to approve
            if (ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR"))
            {
                var managerId = CallerObjectId(ctx);
                items = items.Where(r => r.DesignatedManagerId == managerId).ToList();
            }

            return Results.Ok(items.Select(r => new LeaveRequestSummary(r.Id, r.EmployeeId, r.LeaveType, r.FromDate, r.ToDate, r.TotalDays, r.Status, r.RejectionReason)));
        });

        // Manager/HR: all leaves regardless of employee, optional status filter
        g.MapGet("/all", async (HttpContext ctx, [FromQuery] string? status, [FromServices] ILeaveRepository repo) =>
        {
            if (!ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR")) return Results.Forbid();

            LeaveStatus? parsedStatus = null;
            if (status is not null)
            {
                if (!Enum.TryParse<LeaveStatus>(status, ignoreCase: true, out var s))
                    return Results.BadRequest($"Invalid status '{status}'.");
                parsedStatus = s;
            }

            var items = await repo.ListAllAsync(parsedStatus);
            return Results.Ok(items.Select(r => new LeaveRequestSummary(r.Id, r.EmployeeId, r.LeaveType, r.FromDate, r.ToDate, r.TotalDays, r.Status, r.RejectionReason)));
        });

        g.MapGet("/{employeeId:guid}", async (Guid employeeId, HttpContext ctx, [FromQuery] string? status, [FromServices] GetLeaveRequestsQueryHandler handler) =>
        {
            if (!CanAccessEmployee(ctx, employeeId)) return Results.Forbid();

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

        g.MapGet("/{employeeId:guid}/balance", async (Guid employeeId, HttpContext ctx, [FromServices] GetLeaveBalancesQueryHandler handler) =>
        {
            if (!CanAccessEmployee(ctx, employeeId)) return Results.Forbid();

            var result = await handler.HandleAsync(new GetLeaveBalancesQuery(employeeId));
            return Results.Ok(result);
        });

        g.MapPatch("/{id:guid}/withdraw", async (Guid id, HttpContext ctx, [FromServices] WithdrawLeaveCommandHandler handler, [FromServices] GetLeaveRequestByIdQueryHandler query) =>
        {
            var callerId = CallerObjectId(ctx);
            if (callerId is null) return Results.Unauthorized();

            var leave = await query.HandleAsync(new GetLeaveRequestByIdQuery(id));
            if (leave is null) return Results.NotFound();
            if (leave.EmployeeId != callerId) return Results.Forbid();

            await handler.HandleAsync(new WithdrawLeaveCommand(id));
            return Results.NoContent();
        });

        g.MapPatch("/{id:guid}/cancel", async (Guid id, HttpContext ctx, [FromBody] CancelRequest req, [FromServices] CancelLeaveCommandHandler handler, [FromServices] GetLeaveRequestByIdQueryHandler query) =>
        {
            var callerId = CallerObjectId(ctx);
            if (callerId is null) return Results.Unauthorized();

            var leave = await query.HandleAsync(new GetLeaveRequestByIdQuery(id));
            if (leave is null) return Results.NotFound();
            if (leave.EmployeeId != callerId) return Results.Forbid();

            await handler.HandleAsync(new CancelLeaveCommand(id, req.CancelledOn));
            return Results.NoContent();
        });

        // ── Manager endpoints ─────────────────────────────────────────────────

        g.MapPatch("/{id:guid}/manager-approve", async (Guid id, HttpContext ctx, [FromBody] ApproveRequest req, [FromServices] ApproveByManagerCommandHandler handler, [FromServices] ILeaveRepository repo) =>
        {
            var managerId = CallerObjectId(ctx);
            if (managerId is null) return Results.Unauthorized();

            var leave = await repo.GetByIdAsync(id);
            if (leave is null) return Results.NotFound();
            if (leave.EmployeeId == managerId) return Results.Problem(
                detail: "A manager cannot approve their own leave request.",
                statusCode: 403, title: "Forbidden");
            if (leave.DesignatedManagerId != managerId) return Results.Problem(
                detail: "You are not the designated approver for this request.",
                statusCode: 403, title: "Forbidden");

            await handler.HandleAsync(new ApproveByManagerCommand(id, managerId.Value, req.Comment));
            return Results.NoContent();
        }).RequireAuthorization("ManagerOnly");

        g.MapPatch("/{id:guid}/manager-reject", async (Guid id, HttpContext ctx, [FromBody] RejectRequest req, [FromServices] RejectByManagerCommandHandler handler, [FromServices] ILeaveRepository repo) =>
        {
            var managerId = CallerObjectId(ctx);
            if (managerId is null) return Results.Unauthorized();

            var leave = await repo.GetByIdAsync(id);
            if (leave is null) return Results.NotFound();
            if (leave.EmployeeId == managerId) return Results.Problem(
                detail: "A manager cannot reject their own leave request.",
                statusCode: 403, title: "Forbidden");
            if (leave.DesignatedManagerId != managerId) return Results.Problem(
                detail: "You are not the designated approver for this request.",
                statusCode: 403, title: "Forbidden");

            await handler.HandleAsync(new RejectByManagerCommand(id, managerId.Value, req.Reason));
            return Results.NoContent();
        }).RequireAuthorization("ManagerOnly");

        // ── HR endpoints ──────────────────────────────────────────────────────

        g.MapPatch("/{id:guid}/hr-approve", async (Guid id, HttpContext ctx, [FromBody] ApproveRequest req, [FromServices] ApproveByHrCommandHandler handler) =>
        {
            var hrId = CallerObjectId(ctx);
            if (hrId is null) return Results.Unauthorized();

            await handler.HandleAsync(new ApproveByHrCommand(id, hrId.Value, req.Comment));
            return Results.NoContent();
        }).RequireAuthorization("HrOnly");

        g.MapPatch("/{id:guid}/hr-reject", async (Guid id, HttpContext ctx, [FromBody] RejectRequest req, [FromServices] RejectByHrCommandHandler handler) =>
        {
            var hrId = CallerObjectId(ctx);
            if (hrId is null) return Results.Unauthorized();

            await handler.HandleAsync(new RejectByHrCommand(id, hrId.Value, req.Reason));
            return Results.NoContent();
        }).RequireAuthorization("HrOnly");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Guid? CallerObjectId(HttpContext ctx)
    {
        var oid = ctx.User.GetObjectId();
        return Guid.TryParse(oid, out var id) ? id : null;
    }

    private static bool CanAccessEmployee(HttpContext ctx, Guid employeeId)
    {
        var callerId = CallerObjectId(ctx);
        if (callerId == employeeId) return true;
        return ctx.User.IsInRole("Manager") || ctx.User.IsInRole("HR");
    }
}

public record ApproveRequest(string Comment);
public record RejectRequest(string Reason);
public record SubmitLeaveRequest(LeaveType LeaveType, DateOnly FromDate, DateOnly ToDate);
public record CancelRequest(DateOnly CancelledOn);
