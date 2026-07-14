using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Middleware;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            InvalidOperationException                                      => (StatusCodes.Status400BadRequest,          "Bad Request"),
            ArgumentException                                              => (StatusCodes.Status400BadRequest,          "Bad Request"),
            KeyNotFoundException                                           => (StatusCodes.Status404NotFound,            "Not Found"),
            JsonException                                                  => (StatusCodes.Status400BadRequest,          "Invalid Request Body"),
            FormatException                                                => (StatusCodes.Status400BadRequest,          "Invalid Format"),
            Microsoft.AspNetCore.Http.BadHttpRequestException bad         => (bad.StatusCode,                           "Bad Request"),
            _                                                              => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        if (status >= 500)
            logger.LogError(exception, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            logger.LogWarning("Client error {Status} on {Method} {Path}: {Message}", status, context.Request.Method, context.Request.Path, exception.Message);

        // Domain messages are safe to surface for 4xx. Never expose internals for 5xx.
        var detail = status < 500
            ? exception.Message
            : "An unexpected error occurred. Please try again later.";

        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
