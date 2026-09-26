using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.Reports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// The §38 reports that had no implementation: stock aging, inventory turnover, purchase analysis
/// and open commitments.
///
/// Aging and purchase analysis require <c>inventory:cost:view</c> rather than the general reports
/// permission, because both put a value on what the hospital holds and pays. Seeing how much stock
/// there is and seeing what it cost are different rights (spec §31.1).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/reports")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryReportsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// How long stock has been sitting and what it is worth. Quantity is aged against the receipts
    /// that brought it in, so a warehouse holding new and year-old stock of the same item shows both
    /// rather than an average that hides the problem.
    /// </summary>
    [HttpGet("stock-aging")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> StockAging([FromQuery] Guid? warehouseId, CancellationToken ct)
    {
        var result = await sender.Send(new GetStockAgingQuery(warehouseId), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Turnover by item and category over a period. A null ratio means the item was not stocked at
    /// all, which is a different finding from a turnover of zero.
    /// </summary>
    [HttpGet("inventory-turnover")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> InventoryTurnover(
        [FromQuery] DateOnly periodStart, [FromQuery] DateOnly periodEnd, [FromQuery] Guid? warehouseId, CancellationToken ct)
    {
        var result = await sender.Send(new GetInventoryTurnoverQuery(warehouseId, periodStart, periodEnd), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Purchasing by supplier over a period, with measured lead time — the days between ordering and
    /// the first receipt, rather than the lead time the supplier record promises.
    /// </summary>
    [HttpGet("purchase-analysis")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> PurchaseAnalysis(
        [FromQuery] DateOnly periodStart, [FromQuery] DateOnly periodEnd, [FromQuery] Guid? supplierId, CancellationToken ct)
    {
        var result = await sender.Send(new GetPurchaseAnalysisQuery(periodStart, periodEnd, supplierId), ct);
        return result.ToActionResult(this);
    }

    /// <summary>What has been ordered and not yet received, with the remaining quantity and value.</summary>
    [HttpGet("open-commitments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> OpenCommitments([FromQuery] Guid? supplierId, CancellationToken ct)
    {
        var result = await sender.Send(new GetOpenCommitmentsQuery(supplierId), ct);
        return result.ToActionResult(this);
    }
}
