using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.RecurringJournals;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Journal templates and recurring journals (spec §82, §176-177). Scheduled occurrences are generated nightly by
/// Hangfire, once each however often generation runs (spec §164); <see cref="GenerateDue"/> runs it on demand.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/recurring-journals")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RecurringJournalsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListRecurringJournalsQuery(), cancellationToken)).ToActionResult(this);

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateRecurringJournalCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Edits the template's name, lines and schedule; entries already generated are untouched.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRecurringJournalCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command with { Id = id }, cancellationToken)).ToActionResult(this);

    /// <summary>Pauses or resumes a schedule.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetRecurringJournalActiveCommand(id, request.Active), cancellationToken)).ToActionResult(this);

    /// <summary>Drafts one journal entry from the template, outside its schedule.</summary>
    [HttpPost("{id:guid}/journal-entries")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateEntry(Guid id, [FromBody] CreateEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateJournalFromTemplateCommand(id, request.EntryDate), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Generates every occurrence due by today now, instead of waiting for the nightly run.</summary>
    [HttpPost("generate-due")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateDue(CancellationToken cancellationToken) =>
        (await sender.Send(new GenerateDueRecurringJournalsCommand(), cancellationToken)).ToActionResult(this);

    public sealed record SetActiveRequest(bool Active);

    public sealed record CreateEntryRequest(DateOnly EntryDate);
}
