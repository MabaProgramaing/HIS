using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.Recalls;
using GreenLand.Application.Features.Pharmacy.Shortages;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The medication shortage board (spec §40). A shortage is a governance decision, not a stock reading:
/// Inventory knows how many units are left, only the pharmacy knows the supplier has stopped shipping.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/shortages")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class MedicationShortagesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? medicationConceptId,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] bool? activeOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListShortagesQuery(
            medicationConceptId, pharmacyLocationId, activeOnly ?? true, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Live shortages with the cover left, the orders they will bite, and whether an alternative exists.</summary>
    [HttpGet("board")]
    public async Task<IActionResult> Board([FromQuery] Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetShortageBoardQuery(pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// What will bite and when (spec §9; HIS-125): on-hand and what is still coming, against open
    /// demand and the measured rate of use, sorted by time-to-shortage.
    ///
    /// <para>
    /// Beside the declared-shortage board above, never folded into it — a declared shortage is a
    /// governance fact about a supplier, and a projection is a stock reading.
    /// </para>
    /// </summary>
    [HttpGet("projection")]
    public async Task<IActionResult> Projection(
        [FromQuery] Guid pharmacyLocationId, [FromQuery] int horizonDays, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ProjectedShortageQuery(pharmacyLocationId, horizonDays == 0 ? ShortageProjection.DefaultHorizonDays : horizonDays),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Declare(DeclareShortageCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateShortageRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateShortageCommand(
            id, request.Severity, request.ReasonItemId, request.ExpectedResolutionDate, request.Source, request.Guidance);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(
        Guid id, [FromBody] ResolveShortageRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveShortageCommand(id, request.EndDate), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateShortageRequest(
    ShortageSeverity Severity,
    Guid ReasonItemId,
    DateOnly? ExpectedResolutionDate,
    string? Source,
    string? Guidance);

public sealed record ResolveShortageRequest(DateOnly EndDate);

/// <summary>
/// The clinical half of a recall (spec §39). Inventory owns the recall record and blocks what is still
/// on the shelf; this reaches what already left — the dispensed doses and the compounded batches — and
/// tracks the chase to a documented end.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/recalls")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyRecallsController(ISender sender) : ControllerBase
{
    /// <summary>The recalls pharmacy has work on, with the follow-up counts alongside.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool? activeOnly, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var query = new ListPharmacyRecallsQuery(activeOnly ?? true, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{productRecallId:guid}/follow-ups")]
    public async Task<IActionResult> FollowUps(
        Guid productRecallId, [FromQuery] bool openOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRecallFollowUpsQuery(productRecallId, openOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Whether the pharmacy side of this recall can honestly be reported as reconciled.</summary>
    [HttpGet("{productRecallId:guid}/reconciliation")]
    public async Task<IActionResult> Reconciliation(Guid productRecallId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRecallReconciliationQuery(productRecallId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Traces the recalled lots to what already left the pharmacy. Safe to re-run.</summary>
    [HttpPost("{productRecallId:guid}/follow-ups")]
    public async Task<IActionResult> Generate(Guid productRecallId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateRecallFollowUpsCommand(productRecallId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Everything about one recall in the shape somebody has to answer for it (spec §39).</summary>
    [HttpGet("{productRecallId:guid}/traceability")]
    public async Task<IActionResult> Traceability(Guid productRecallId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecallTraceabilityQuery(productRecallId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Takes what is still on the pharmacy's shelves off it. Safe to re-run.</summary>
    [HttpPost("{productRecallId:guid}/quarantine")]
    public async Task<IActionResult> Quarantine(Guid productRecallId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new QuarantineRecalledStockCommand(productRecallId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Closes the recall. Refused while anything that left the pharmacy is unaccounted for.</summary>
    [HttpPost("{productRecallId:guid}/close")]
    public async Task<IActionResult> Close(
        Guid productRecallId, [FromBody] CloseRecallRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseRecallCommand(productRecallId, request.ClosureNote), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("follow-ups/{id:guid}")]
    public async Task<IActionResult> RecordOutcome(
        Guid id, [FromBody] RecallFollowUpOutcomeRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordRecallFollowUpCommand(
            id, request.Status, request.PatientContactReference, request.EvidenceReference, request.Notes,
            request.RetrievedQuantity, request.AttachmentId);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The ward has seen it. Progress, not closure.</summary>
    [HttpPost("follow-ups/{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeRecallFollowUpCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record RecallFollowUpOutcomeRequest(
    RecallFollowUpStatus Status,
    string? PatientContactReference,
    string? EvidenceReference,
    string? Notes,
    decimal? RetrievedQuantity,
    Guid? AttachmentId);

public sealed record CloseRecallRequest(string? ClosureNote);
