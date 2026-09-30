using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The controlled-drug accountability layer (spec §22): the perpetual register, shift counts and
/// discrepancy investigations.
///
/// The register is custody, not stock. Inventory still owns the physical quantity; every register
/// entry that corresponds to a movement carries that movement's transaction id, so the two reconcile
/// to the same events. There is deliberately no endpoint that edits a posted entry — a correction is
/// a reversal that names what it reverses.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/controlled")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ControlledDrugsController(ISender sender) : ControllerBase
{
    /// <summary>The register for one product at one location over a period, with the running balance.</summary>
    [HttpGet("register")]
    public async Task<IActionResult> Register(
        [FromQuery] Guid pharmacyLocationId,
        [FromQuery] Guid medicationProductId,
        [FromQuery] DateTimeOffset periodStart,
        [FromQuery] DateTimeOffset periodEnd,
        [FromQuery] Guid? stockLotId,
        CancellationToken cancellationToken)
    {
        var query = new GetControlledRegisterQuery(
            pharmacyLocationId, medicationProductId, periodStart, periodEnd, stockLotId);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("reconciliations")]
    public async Task<IActionResult> Reconciliations(
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] Guid? medicationProductId,
        [FromQuery] ControlledReconciliationStatus? status,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListControlledReconciliationsQuery(
            pharmacyLocationId, medicationProductId, status, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records a shift or daily count. The expected balance is computed from the register, never
    /// supplied — letting the counter type both numbers would make a variance impossible to have.
    /// </summary>
    [HttpPost("reconciliations")]
    [Idempotent]
    public async Task<IActionResult> RecordReconciliation(
        RecordControlledReconciliationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("reconciliations/{id:guid}/close")]
    public async Task<IActionResult> CloseReconciliation(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseControlledReconciliationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("discrepancies")]
    public async Task<IActionResult> Discrepancies(
        [FromQuery] ControlledDiscrepancyStatus? status,
        [FromQuery] bool openOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListControlledDiscrepanciesQuery(status, openOnly, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("discrepancies/{id:guid}/owner")]
    public async Task<IActionResult> AssignOwner(
        Guid id, [FromBody] AssignOwnerRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignDiscrepancyOwnerCommand(id, request.OwnerUserId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("discrepancies/{id:guid}/escalate")]
    public async Task<IActionResult> Escalate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EscalateDiscrepancyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("discrepancies/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(
        Guid id, [FromBody] ResolveDiscrepancyRequest request, CancellationToken cancellationToken)
    {
        var command = new ResolveDiscrepancyCommand(
            id, request.ResolutionReasonItemId, request.Findings, request.EvidenceReference);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AssignOwnerRequest(Guid OwnerUserId);

public sealed record ResolveDiscrepancyRequest(Guid ResolutionReasonItemId, string Findings, string? EvidenceReference);
