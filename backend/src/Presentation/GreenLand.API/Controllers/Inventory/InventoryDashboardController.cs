using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetConsumptionTrend;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetCoverHeatmap;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetDashboardOverview;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetNavCounts;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetStockMovementByWarehouse;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetTopConsumedItems;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Backend data layer for the inventory dashboard: aggregate analytics derived purely from the
/// InventoryTransaction ledger (no stored aggregates), consumed by the dashboard widgets built in
/// a later phase. Kept separate from InventoryLedgerController to avoid that controller growing
/// unbounded as more report-style endpoints are added.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/dashboard")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryDashboardController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Dashboard v2 (HIS-061): the seven "what needs me today" tiles with their drill-down routes and the
    /// caller's newest inventory alerts, from three grouped reads.
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] Guid? warehouseId, [FromQuery] int expiringWithinDays = 30, [FromQuery] int alertLimit = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetDashboardOverviewQuery(warehouseId, expiringWithinDays, alertLimit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Days of cover per warehouse and item category over a trailing window (HIS-052 grouped for the dashboard heatmap).</summary>
    [HttpGet("cover-heatmap")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCoverHeatmap([FromQuery] int windowDays = 30, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetCoverHeatmapQuery(windowDays), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Ranks items by total quantity issued over a trailing window, optionally filtered to one warehouse.</summary>
    /// <param name="top">Number of items to return (default 10).</param>
    /// <param name="monthsBack">Number of months of history to include (default 3).</param>
    /// <param name="warehouseId">Optional warehouse filter.</param>
    [HttpGet("top-consumed-items")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTopConsumedItems(
        [FromQuery] int top, [FromQuery] int monthsBack, [FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var query = new GetTopConsumedItemsQuery(top == 0 ? 10 : top, monthsBack == 0 ? 3 : monthsBack, warehouseId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reports monthly total issued quantity across all items over a trailing window, optionally scoped to one item/warehouse.</summary>
    /// <param name="monthsBack">Number of months of history to include (default 12).</param>
    /// <param name="itemId">Optional item filter.</param>
    /// <param name="warehouseId">Optional warehouse filter.</param>
    [HttpGet("consumption-trend")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConsumptionTrend(
        [FromQuery] int monthsBack, [FromQuery] Guid? itemId, [FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var query = new GetConsumptionTrendQuery(monthsBack == 0 ? 12 : monthsBack, itemId, warehouseId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reports total inbound and outbound quantity per active warehouse over a trailing window.</summary>
    /// <param name="monthsBack">Number of months of history to include (default 3).</param>
    [HttpGet("stock-movement-by-warehouse")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStockMovementByWarehouse([FromQuery] int monthsBack, CancellationToken cancellationToken)
    {
        var query = new GetStockMovementByWarehouseQuery(monthsBack == 0 ? 3 : monthsBack);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The counts behind the sidebar badges: how much is waiting in each queue. One cheap, cached
    /// (30 s), facility-scoped read, polled by every page of the module, so it is deliberately not a
    /// report -- each number is a status count that matches the corresponding list's queue filter.
    /// </summary>
    [HttpGet("nav-counts")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNavCounts([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetNavCountsQuery { FacilityId = facilityId }, cancellationToken);
        return result.ToActionResult(this);
    }
}
