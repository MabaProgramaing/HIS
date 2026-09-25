using GreenLand.Application.Common.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.API.Middleware;

/// <summary>
/// Catches whatever ExceptionHandlingBehavior rethrew (truly unexpected failures only —
/// expected business failures never reach here, they come back as a failed Result) and
/// maps it to an RFC 7807 ProblemDetails response.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled exception on {Path}", httpContext.Request.Path);

        // A duplicate joins the concurrency conflict here rather than getting its own mechanism: both are
        // raised below every handler, inside SaveChanges, where there is no Result to return, and both are a
        // 409 the caller can act on. Before HIS-224 a unique violation fell through to the 500 below.
        var problemDetails = exception switch
        {
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Record.ConcurrencyConflict",
                Detail = "This record was changed by someone else since you loaded it. Reload and try again.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                Instance = httpContext.Request.Path
            },
            UniqueConstraintViolationException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Record.DuplicateValue",
                Detail = "A record with that value already exists. Change it and try again.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                Instance = httpContext.Request.Path
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Type = "https://datatracker.ietf.org/doc/html/rfc7231#section-6.6.1",
                Instance = httpContext.Request.Path
            },
        };

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = problemDetails.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
