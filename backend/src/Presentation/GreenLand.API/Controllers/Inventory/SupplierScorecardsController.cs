using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.SupplierPerformance;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Supplier performance scorecards (spec §28).
///
/// Every figure is derived from documents the hospital already holds -- purchase orders, receipts,
/// inspections -- and nothing is stored. A scorecard that keeps its own copy of the numbers drifts
/// away from the ledger, and then two screens disagree about the same supplier with no way to tell
/// which is right.
///
/// Three measures, because a supplier can be excellent on one and poor on another: on-time (did it
/// arrive when they said), quality (how much passed inspection), and fill rate (did they send what was
/// ordered). The composite is weighted rather than averaged, and every component is reported beside it.
///
/// A supplier with no activity comes back unrated rather than zero-rated. "No deliveries" and "no
/// deliveries on time" look identical as a number and mean opposite things.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/supplier-scorecards")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierScorecardsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Scores suppliers over a period, best first. Lateness is measured against the confirmed delivery
    /// date where the supplier gave one, falling back to the requested date -- judging them against a
    /// date they never agreed to measures the buyer's optimism, not their reliability.
    /// </summary>
    /// <param name="periodStart">First day of the window, inclusive.</param>
    /// <param name="periodEnd">Last day of the window, inclusive.</param>
    /// <param name="supplierId">Restricts the report to one supplier.</param>
    /// <param name="onTimeWeight">Weight of the on-time measure in the composite (default 0.4).</param>
    /// <param name="qualityWeight">Weight of the inspection-acceptance measure (default 0.4).</param>
    /// <param name="fillRateWeight">Weight of the fill-rate measure (default 0.2).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? supplierId,
        [FromQuery] decimal? onTimeWeight,
        [FromQuery] decimal? qualityWeight,
        [FromQuery] decimal? fillRateWeight,
        CancellationToken cancellationToken)
    {
        var query = new GetSupplierScorecardsQuery(
            periodStart, periodEnd, supplierId,
            onTimeWeight ?? 0.4m, qualityWeight ?? 0.4m, fillRateWeight ?? 0.2m);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
