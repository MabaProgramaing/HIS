using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.InventoryPosting;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The stock movements that reached the general ledger and produced no journal entry (HIS-156).
///
/// <para>
/// <c>InventoryCostToJournalHandler</c> deliberately skips posting when the accounts are unmapped or no
/// fiscal period is open, on the correct principle that a stock movement must never fail because
/// bookkeeping is unconfigured. Its comment called finance catching up afterwards "a reconciliation, not
/// a lost transaction" — and until this existed there was nothing to reconcile from, because the outbox
/// row was already marked Published and the dispatcher only ever revisits Pending or Failed rows.
/// </para>
///
/// <para>
/// This is that reconciliation: the set is <b>derived</b> from movements with no journal entry carrying
/// their source stamp, and each reason is recomputed against the <b>current</b> configuration, so a
/// movement whose missing account has since been mapped reports as ready rather than as a historical
/// complaint.
/// </para>
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/inventory-posting-gaps")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryPostingGapsController(ISender sender) : ControllerBase
{
    /// <summary>Lists un-journalled stock movements with the reason each is currently blocked.</summary>
    /// <param name="facilityId">Optional: only movements staged for this facility.</param>
    /// <param name="take">Maximum rows to return (default 200).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId, [FromQuery] int take = 200, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListUnpostedInventoryMovementsQuery(facilityId, take), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>How many there are — the number a finance dashboard shows.</summary>
    [HttpGet("count")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Count([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CountUnpostedInventoryMovementsQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Puts one movement back in front of the dispatcher. An explicit action rather than an automatic
    /// retry, because the thing that blocked it is a configuration decision a person has to make first.
    /// </summary>
    [HttpPost("{eventId:guid}/redrive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Redrive(Guid eventId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RedriveInventoryPostingCommand(eventId), cancellationToken);
        return result.ToActionResult(this);
    }
}
