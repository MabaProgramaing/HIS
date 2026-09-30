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
            // HIS-238: a guard clause is the caller getting it wrong, not the server failing. The domain
            // holds 1,993 `throw new ArgumentException` and 187 ArgumentOutOfRangeException, 667 of the
            // former guarding IsNullOrWhiteSpace -- and every one of them reached the 500 below. A blank
            // amendment on a discharge summary was reported to the user as "An unexpected error occurred"
            // and logged as an unhandled server fault.
            //
            // ArgumentNullException IS EXCLUDED, and the exclusion is measured rather than cautious: the
            // domain throws it ZERO times, while `ArgumentNullException.ThrowIfNull` appears 44 times
            // across src guarding injected dependencies and internal invariants. Those are programming
            // faults, and a 400 would tell the caller to fix their request when the bug is ours. Its
            // sibling ArgumentOutOfRangeException stays IN: a quantity or an index out of range is the
            // caller getting it wrong, exactly like a blank string.
            //
            // The message is surfaced, as the handlers that catch InvalidOperationException already do
            // (see DischargeSummaryCommandHandlers) -- these are developer-written guard sentences
            // ("Amendment text is required."), and suppressing them would leave the caller a 400 with
            // nothing to act on, which is most of the value of this change.
            //
            // THIS IS ONE ARM, NOT A VOCABULARY. It flattens every guard to the same status and shape.
            // The finished design exists elsewhere in this estate: My_Villa's AppException declares an
            // abstract StatusCode, so a new exception type cannot compile without choosing its status,
            // and its middleware catches the base class -- both drifts removed by the type system rather
            // than by discipline. CuraTrack maps five domain types and still sends half its guards
            // through a 500. Building that vocabulary here is a per-call-site decision across 2,747
            // domain throws and is deliberately not this change.
            ArgumentException and not ArgumentNullException => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Request.Invalid",
                Detail = exception.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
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

        // LOGGED BY WHAT IT TURNED OUT TO BE (HIS-238). This used to be an unconditional LogError
        // reading "Unhandled exception on {Path}" -- so a user submitting a blank field was recorded as
        // a server fault, and an error dashboard filled with other people's typos. A 4xx is the caller
        // being told something, which is a Warning at most; the 500 keeps LogError and the stack trace,
        // because that one IS ours.
        if (problemDetails.Status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception on {Path}", httpContext.Request.Path);
        else
            logger.LogWarning("{Status} on {Path}: {Title}", problemDetails.Status, httpContext.Request.Path, problemDetails.Title);

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = problemDetails.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
