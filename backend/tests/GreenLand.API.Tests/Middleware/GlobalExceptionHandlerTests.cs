using GreenLand.API.Middleware;
using GreenLand.Application.Common.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// What an unhandled exception becomes at the edge (HIS-238) — the first tests this mapper has had.
///
/// <para>
/// <b>The traced defect.</b> <c>AmendDischargeSummaryCommand</c> had no validator, so a blank amendment
/// reached <c>DischargeSummary.Amend</c>, which throws <c>ArgumentException("Amendment text is required.")</c>.
/// Its handler catches <c>InvalidOperationException</c> and nothing else — somebody stood at that line,
/// reasoned about domain exceptions, and covered the arm a validator would <i>not</i> have covered while
/// leaving the two a validator <i>would</i>. So the throw arrived here and became <b>500, "An unexpected error
/// occurred.", with no detail</b>, logged as <i>"Unhandled exception on {Path}"</i>. <b>A user typing nothing
/// was recorded as a server fault.</b>
/// </para>
///
/// <para>
/// <b>Why one arm was worth more than 127 validators.</b> The domain holds 1,993 <c>throw new
/// ArgumentException</c>, 667 of them guarding <c>IsNullOrWhiteSpace</c>. Writing validators fixes them one at
/// a time; the arm converts every reachable one from a server fault into a client error at once. The validators
/// are still worth writing — they name the field — which is what
/// <c>CommandValidatorCoverageTests</c> tracks.
/// </para>
/// </summary>
public class GlobalExceptionHandlerTests
{
    private static async Task<(int Status, ProblemDetails Problem)> HandleAsync(Exception exception)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = "/api/v1/emr/discharge-summaries/amend";
        http.Response.Body = new MemoryStream();

        var handled = await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance)
            .TryHandleAsync(http, exception, CancellationToken.None);

        Assert.True(handled, "the handler must report that it handled the exception");

        http.Response.Body.Position = 0;
        var problem = await System.Text.Json.JsonSerializer.DeserializeAsync<ProblemDetails>(
            http.Response.Body, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        return (http.Response.StatusCode, problem!);
    }

    [Fact]
    public async Task ADomainGuardClause_IsA400CarryingItsOwnMessage()
    {
        // The exact throw from DischargeSummary.Amend when the amendment text is blank.
        var (status, problem) = await HandleAsync(
            new ArgumentException("Amendment text is required.", "amendment"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Request.Invalid", problem.Title);

        // The message is surfaced: a 400 with no detail would tell the caller they got something wrong
        // without saying what, which is most of the value of this change.
        Assert.Contains("Amendment text is required.", problem.Detail!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOutOfRangeArgument_IsAlsoA400()
    {
        // ArgumentOutOfRangeException derives from ArgumentException and the domain throws it 187 times: a
        // quantity or an index out of range is the caller getting it wrong, exactly like a blank string.
        var (status, _) = await HandleAsync(new ArgumentOutOfRangeException("quantity", "Quantity must be positive."));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
    }

    [Fact]
    public async Task ANullArgument_IsSTILLA500_BecauseThatOneIsOurs()
    {
        // The deliberate exclusion, and the reason it is measured rather than cautious: the domain throws
        // ArgumentNullException ZERO times, while ArgumentNullException.ThrowIfNull appears 44 times across
        // src guarding injected dependencies and internal invariants. Those are programming faults, and a 400
        // would tell the caller to fix their request when the bug is ours.
        var (status, problem) = await HandleAsync(new ArgumentNullException("dbContext"));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("An unexpected error occurred.", problem.Title);
    }

    [Fact]
    public async Task AConcurrencyConflictIsStillA409()
    {
        // Acceptance (d): the pre-existing arms must not be swallowed by the new one. This one is first in the
        // switch, but DbUpdateConcurrencyException is not an ArgumentException either -- both facts matter,
        // because relying on order alone would be fragile.
        var (status, problem) = await HandleAsync(new DbUpdateConcurrencyException("stale"));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal("Record.ConcurrencyConflict", problem.Title);
    }

    [Fact]
    public async Task AUniqueViolationIsStillA409()
    {
        var (status, problem) = await HandleAsync(new UniqueConstraintViolationException(new Exception("duplicate")));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal("Record.DuplicateValue", problem.Title);
    }

    [Fact]
    public async Task AnythingElseIsStillA500WithNoDetailLeaked()
    {
        // The last resort keeps its shape: no Detail, because an arbitrary exception's message is the one
        // place a stack-shaped string or an internal identifier could reach a caller.
        var (status, problem) = await HandleAsync(new InvalidOperationException("Only a finalized summary can be amended."));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("An unexpected error occurred.", problem.Title);
        Assert.Null(problem.Detail);
    }

    [Fact]
    public async Task EveryResponseCarriesATraceId()
    {
        // Unchanged behaviour, pinned because the mapper had no tests at all before this and the traceId is
        // what connects a reported 400 to its log line.
        var (_, problem) = await HandleAsync(new ArgumentException("Amendment text is required."));

        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }
}
