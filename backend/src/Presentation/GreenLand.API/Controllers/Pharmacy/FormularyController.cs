using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.Formulary;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Formulary governance (spec §6). Decisions are append-only: recording one supersedes the previous
/// version rather than overwriting it, so the status that governed an earlier order stays readable.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/formulary")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class FormularyController(ISender sender) : ControllerBase
{
    /// <summary>The decisions in force on a given date (today when omitted), across medications.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] FormularyStatus? status,
        [FromQuery] bool? requiresApproval,
        [FromQuery] DateOnly? asOf,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListFormularyQuery(search, status, requiresApproval, asOf, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Every version of the formulary decision for one medication, newest first.</summary>
    [HttpGet("medication/{medicationConceptId:guid}")]
    public async Task<IActionResult> History(Guid medicationConceptId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetFormularyHistoryQuery(medicationConceptId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The formulary committee's meetings, each with the agenda built from open formulary requests
    /// (spec §6; HIS-117). Only meetings that actually have a formulary agenda appear -- a
    /// credentialing committee's meeting is not a pharmacy screen.
    /// </summary>
    [HttpGet("committee/meetings")]
    public async Task<IActionResult> CommitteeMeetings(
        [FromQuery] Guid? committeeId = null,
        [FromQuery] bool scheduledOnly = false,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new FormularyCommitteeMeetingsQuery(committeeId, scheduledOnly, limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Tables every open formulary request on the meeting's agenda. Returns how many were added;
    /// running it again adds only what is new.
    /// </summary>
    [HttpPost("committee/meetings/{id:guid}/agenda")]
    public async Task<IActionResult> BuildAgenda(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BuildFormularyAgendaCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records what the committee decided about one agenda item and <b>writes the formulary entry</b>
    /// with its effective date, in one act.
    /// </summary>
    [HttpPost("committee/agenda-items/{id:guid}/decision")]
    public async Task<IActionResult> DecideAgendaItem(
        Guid id, [FromBody] CommitteeDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordFormularyCommitteeDecisionCommand(
                id, request.Outcome, request.DecisionSummary, request.Status, request.EffectiveFrom,
                request.RequiresApproval, request.ReviewDate, request.RationaleNotes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Carries an item to a later meeting, or takes it off the agenda entirely.</summary>
    [HttpPut("committee/agenda-items/{id:guid}/status")]
    public async Task<IActionResult> SetAgendaItemStatus(
        Guid id, [FromBody] AgendaItemStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SetFormularyAgendaItemStatusCommand(id, request.Withdraw, request.Notes), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost("decisions")]
    [Idempotent]
    public async Task<IActionResult> RecordDecision(RecordFormularyDecisionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Corrects a decision's review date, minute reference or rationale -- never its status.</summary>
    [HttpPut("decisions/{id:guid}")]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendFormularyRequest request, CancellationToken cancellationToken)
    {
        var command = new AmendFormularyEntryCommand(id, request.ReviewDate, request.DecisionReference, request.RationaleNotes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AmendFormularyRequest(DateOnly? ReviewDate, string? DecisionReference, string? RationaleNotes);

/// <summary>Governed substitution relationships used by shortage handling and therapeutic interchange (spec §40).</summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/alternatives")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class MedicationAlternativesController(ISender sender) : ControllerBase
{
    [HttpGet("medication/{medicationConceptId:guid}")]
    public async Task<IActionResult> List(
        Guid medicationConceptId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListMedicationAlternativesQuery(medicationConceptId, includeInactive), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SaveMedicationAlternativeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = null }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveMedicationAlternativeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMedicationAlternativeActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CommitteeDecisionRequest(
    GreenLand.Domain.Entities.Hr.CommitteeDecisionOutcome Outcome,
    string DecisionSummary,
    GreenLand.Domain.Entities.Pharmacy.FormularyStatus? Status = null,
    DateOnly? EffectiveFrom = null,
    bool RequiresApproval = false,
    DateOnly? ReviewDate = null,
    string? RationaleNotes = null);

public sealed record AgendaItemStatusRequest(bool Withdraw, string? Notes = null);
