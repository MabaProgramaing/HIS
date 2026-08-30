using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.Analytics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Inventory KPIs (spec §30).
///
/// The dashboard endpoints answer "what happened" -- volumes, top items, movement by warehouse. These
/// answer "how well is this being run": is stock turning over or sitting, how much is expiring unused,
/// how often is a ward short, how much cash is tied up on the shelves.
///
/// Every ratio ships with its numerator and denominator, and is null rather than zero when nothing was
/// measured. A percentage without its basis misleads -- 100% availability across two items reads
/// identically to 100% across two thousand -- and "nothing measured" is not an achievement.
///
/// Valuation uses the most recent recorded receipt cost per item, the same basis as the ABC analysis,
/// so the two reports cannot disagree about what an item is worth. Items never received at a recorded
/// cost contribute nothing rather than a guessed price.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/analytics")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryAnalyticsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Inventory KPIs for a period, with the items where write-offs concentrate and the stock that is
    /// not moving. Items never issued at all are listed first among the slow movers -- they are the
    /// worst case, and a made-up "infinite days of stock" would sort them alongside real figures.
    /// </summary>
    /// <param name="periodStart">First day of the window, inclusive.</param>
    /// <param name="periodEnd">Last day of the window, inclusive.</param>
    /// <param name="warehouseId">Restricts every figure to one warehouse.</param>
    /// <param name="topCount">How many rows to return in each concentration list (default 10).</param>
    [HttpGet("kpis")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetKpis(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? warehouseId,
        [FromQuery] int topCount,
        CancellationToken cancellationToken)
    {
        var query = new GetInventoryKpisQuery(periodStart, periodEnd, warehouseId, topCount == 0 ? 10 : topCount);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
