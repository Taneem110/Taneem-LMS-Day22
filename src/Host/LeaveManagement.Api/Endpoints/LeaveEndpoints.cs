using LeaveManagement.Leave.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using LeaveManagement.Leave.Application.Commands;
using LeaveManagement.Leave.Application.Interfaces;
using LeaveManagement.Leave.Application.Queries;
using Microsoft.Identity.Web;

namespace LeaveManagement.Api.Endpoints;

public static class LeaveEndpoints
{
    public static void MapLeaveEndpoints(this WebApplication app)
    {
        // Singleton resolved once; lambdas close over it so GetChangeToken() is called per-request.
        var invalidator = app.Services.GetRequiredService<LeaveCacheInvalidator>();

        var g = app.MapGroup("/api/v1/leaves").WithTags("Leave").RequireAuthorization("AnyAppUser");

        // ── Employee endpoints ────────────────────────────────────────────────

        g.MapPost("/", async (HttpContext ctx, [FromBody] SubmitLeaveRequest req, [FromServices] SubmitLeaveCommandHandler handler) =>
        {
            var employeeId = CallerObjectId(ctx);
            if (employeeId is null) return Results.Unauthorized();

            // Endpoint-level guard — cheap structural checks before touching the domain
            if (req.FromDate == default || req.ToDate == default)
                return Results.Problem(detail: "Both start and end dates are required.", statusCode: 400, title: "Invalid Request");
            if (req.ToDate < req.FromDate)
                return Results.Problem(detail: "End date must be on or after start date.", statusCode: 400, title: "Invalid Request");

            var id = await handler.HandleAsync(new SubmitLeaveCommand(
                employeeId.Value, req.LeaveType, req.FromDate, req.ToDate));
            invalidator.Invalidate();
            return Results.Created($"/api/v1/leaves/{id}/detail", id);
        });

        // Manager/HR: list requests with a given status, paginated (managers scoped to their direct reports)
        g.MapGet("/pending", async (HttpContext ctx, [FromQuery] string status, [FromQuery] int? page, [FromQuery] int? pageSize, [FromServices] ILeaveRepository repo, [FromServices] IMemoryCache cache) =>
        {
            if (!ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR")) return Results.Forbid();
            if (!Enum.TryParse<LeaveManagement.Leave.Domain.LeaveStatus>(status, ignoreCase: true, out var s))
                return Results.BadRequest($"Invalid status '{status}'.");

            var p  = Math.Max(1, page ?? 1);
            var ps = Math.Clamp(pageSize ?? 20, 1, 100);

            Guid? managerId = null;
            if (ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR"))
                managerId = CallerObjectId(ctx);

            var key = $"pending:{s}:{managerId}:{p}:{ps}";
            if (!cache.TryGetValue(key, out object? cached))
            {
                var (items, total) = await repo.ListByStatusPagedAsync(s, p, ps, managerId);
                cached = new { items = items.Select(r => new LeaveRequestSummary(r.Id, r.EmployeeId, r.LeaveType, r.FromDate, r.ToDate, r.TotalDays, r.Status, r.RejectionReason)), total, page = p, pageSize = ps };
                cache.Set(key, cached, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromSeconds(30))
                    .AddExpirationToken(invalidator.GetChangeToken()));
            }
            return Results.Ok(cached);
        });

        // Manager/HR: all leaves regardless of employee, optional status + name filters, paginated
        g.MapGet("/all", async (HttpContext ctx, [FromQuery] string? status, [FromQuery] string? employeeName, [FromQuery] int? page, [FromQuery] int? pageSize, [FromServices] ILeaveRepository repo, [FromServices] IMemoryCache cache) =>
        {
            if (!ctx.User.IsInRole("Manager") && !ctx.User.IsInRole("HR")) return Results.Forbid();

            LeaveStatus? parsedStatus = null;
            if (status is not null)
            {
                if (!Enum.TryParse<LeaveStatus>(status, ignoreCase: true, out var s))
                    return Results.BadRequest($"Invalid status '{status}'.");
                parsedStatus = s;
            }

            var p    = Math.Max(1, page ?? 1);
            var ps   = Math.Clamp(pageSize ?? 20, 1, 100);
            var name = string.IsNullOrWhiteSpace(employeeName) ? null : employeeName.Trim();

            var key = $"all:{parsedStatus}:{name}:{p}:{ps}";
            if (!cache.TryGetValue(key, out object? cached))
            {
                var (items, total) = await repo.ListAllPagedAsync(parsedStatus, p, ps, name);
                cached = new { items = items.Select(r => new LeaveRequestSummary(r.Id, r.EmployeeId, r.LeaveType, r.FromDate, r.ToDate, r.TotalDays, r.Status, r.RejectionReason)), total, page = p, pageSize = ps };
                cache.Set(key, cached, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromSeconds(30))
                    .AddExpirationToken(invalidator.GetChangeToken()));
            }
            return Results.Ok(cached);
        });

        g.MapGet("/{employeeId:guid}", async (Guid employeeId, HttpContext ctx, [FromQuery] string? status, [FromServices] GetLeaveRequestsQueryHandler handler, [FromServices] IMemoryCache cache) =>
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
            var key = $"leaves:{employeeId}:{parsedStatus}";
            if (!cache.TryGetValue(key, out object? cached))
            {
                cached = await handler.HandleAsync(new GetLeaveRequestsQuery(employeeId, parsedStatus));
                cache.Set(key, cached, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromSeconds(30))
                    .AddExpirationToken(invalidator.GetChangeToken()));
            }
            return Results.Ok(cached);
        });

        g.MapGet("/{id:guid}/detail", async (Guid id, [FromServices] GetLeaveRequestByIdQueryHandler handler) =>
        {
            var result = await handler.HandleAsync(new GetLeaveRequestByIdQuery(id));
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        g.MapGet("/{employeeId:guid}/balance", async (Guid employeeId, HttpContext ctx, [FromServices] GetLeaveBalancesQueryHandler handler, [FromServices] IMemoryCache cache) =>
        {
            if (!CanAccessEmployee(ctx, employeeId)) return Results.Forbid();

            var key = $"balance:{employeeId}";
            if (!cache.TryGetValue(key, out object? cached))
            {
                cached = await handler.HandleAsync(new GetLeaveBalancesQuery(employeeId));
                cache.Set(key, cached, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(1))
                    .AddExpirationToken(invalidator.GetChangeToken()));
            }
            return Results.Ok(cached);
        });

        g.MapPatch("/{id:guid}/withdraw", async (Guid id, HttpContext ctx, [FromServices] WithdrawLeaveCommandHandler handler, [FromServices] GetLeaveRequestByIdQueryHandler query) =>
        {
            var callerId = CallerObjectId(ctx);
            if (callerId is null) return Results.Unauthorized();

            var leave = await query.HandleAsync(new GetLeaveRequestByIdQuery(id));
            if (leave is null) return Results.NotFound();
            if (leave.EmployeeId != callerId) return Results.Forbid();

            await handler.HandleAsync(new WithdrawLeaveCommand(id));
            invalidator.Invalidate();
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
            invalidator.Invalidate();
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
            invalidator.Invalidate();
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
            invalidator.Invalidate();
            return Results.NoContent();
        }).RequireAuthorization("ManagerOnly");

        // ── HR endpoints ──────────────────────────────────────────────────────

        g.MapPatch("/{id:guid}/hr-approve", async (Guid id, HttpContext ctx, [FromBody] ApproveRequest req, [FromServices] ApproveByHrCommandHandler handler) =>
        {
            var hrId = CallerObjectId(ctx);
            if (hrId is null) return Results.Unauthorized();

            await handler.HandleAsync(new ApproveByHrCommand(id, hrId.Value, req.Comment));
            invalidator.Invalidate();
            return Results.NoContent();
        }).RequireAuthorization("HrOnly");

        g.MapPatch("/{id:guid}/hr-reject", async (Guid id, HttpContext ctx, [FromBody] RejectRequest req, [FromServices] RejectByHrCommandHandler handler) =>
        {
            var hrId = CallerObjectId(ctx);
            if (hrId is null) return Results.Unauthorized();

            await handler.HandleAsync(new RejectByHrCommand(id, hrId.Value, req.Reason));
            invalidator.Invalidate();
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
