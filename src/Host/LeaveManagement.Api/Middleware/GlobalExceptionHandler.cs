using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LeaveManagement.Api.Middleware;

public class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            InvalidOperationException                   => (StatusCodes.Status400BadRequest,          "Bad Request"),
            KeyNotFoundException                        => (StatusCodes.Status404NotFound,            "Not Found"),
            JsonException                               => (StatusCodes.Status400BadRequest,          "Invalid Request Body"),
            FormatException                             => (StatusCodes.Status400BadRequest,          "Invalid Format"),
            // Minimal-API model binding throws BadHttpRequestException for malformed bodies.
            // Use the status code it already carries (400 for malformed JSON, etc.) rather
            // than letting it fall through to 500.
            Microsoft.AspNetCore.Http.BadHttpRequestException bad => (bad.StatusCode,                "Bad Request"),
            _                                           => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        var detail = exception.InnerException is not null
            ? $"{exception.Message} → {exception.InnerException.Message}"
            : exception.Message;

        var problem = new ProblemDetails
        {
            Status = status,
            Title  = title,
            Detail = detail
        };

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
