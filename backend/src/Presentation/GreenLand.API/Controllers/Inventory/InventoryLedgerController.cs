using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Commands.RebuildStockBalance;
using GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockAvailability;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Features.Inventory.Issues.Queries.GetIssuesList;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;
using GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSupplierScorecards;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// The inventory ledger is the single source of truth for stock movement: transactions are
/// immutable once posted, never updated or deleted. Stock balances are always derived by summing
/// the ledger, never stored directly. Corrections are made by posting a reversal transaction, not
/// by editing history.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/ledger")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryLedgerController(ISender sender) : ControllerBase
{
    /// <summary>Lists posted inventory transactions, optionally filtered by item/warehouse, using cursor pagination.</summary>
    /// <param name="afterId">The <c>id</c> of the last transaction from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of transactions to return (default 20).</param>
    [HttpGet("transactions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListTransactions(
        [FromQuery] Guid? itemId, [FromQuery] Guid? warehouseId, [FromQuery] Guid? afterId, [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListInventoryTransactionsQuery(itemId, warehouseId, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Reports posted Issue transactions as a dedicated, filterable document list -- the same ledger
    /// data as <see cref="ListTransactions"/> but restricted to stock issued out (to a department,
    /// requester, etc.), using cursor pagination.
    /// </summary>
    /// <param name="fromDate">Optional inclusive lower bound on the transaction date.</param>
    /// <param name="toDate">Optional inclusive upper bound on the transaction date.</param>
    /// <param name="afterId">The <c>id</c> of the last issue from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of issues to return (default 20).</param>
    /// <param name="executedBy">Optional case-sensitive substring match against the posting user's identifier.</param>
    [HttpGet("issues")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListIssues(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? itemId, [FromQuery] Guid? destinationWarehouseId, [FromQuery] Guid? afterId,
        [FromQuery] int pageSize, [FromQuery] string? executedBy, CancellationToken cancellationToken)
    {
        var query = new GetIssuesListQuery(
            fromDate, toDate, warehouseId, itemId, destinationWarehouseId, afterId, pageSize == 0 ? 20 : pageSize,
            executedBy);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Posts a new inventory transaction, the only sanctioned way to change on-hand quantity. Outbound
    /// transaction types (issue, negative adjustment, etc.) are rejected if they would take on-hand
    /// quantity below zero for the item/warehouse. Also fails if the item, warehouse, or location does
    /// not exist, or the location does not belong to the specified warehouse.
    /// </summary>
    [HttpPost("transactions")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> PostTransaction(PostInventoryTransactionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Reverses a posted transaction by posting a new transaction of the opposite direction, linked
    /// back to the original. The original transaction is never modified or deleted. Fails if the
    /// transaction was already reversed, or if reversing an inbound transaction would take on-hand
    /// quantity below zero.
    /// </summary>
    /// <param name="id">The id of the transaction to reverse.</param>
    [HttpPost("transactions/{id:guid}/reverse")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ReverseTransaction(Guid id, [FromBody] ReverseTransactionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReverseInventoryTransactionCommand(id, request.ReasonCode), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Corrects only the ReferenceNumber/ReasonCode metadata on an already-posted transaction (e.g. a
    /// typo in a requisition slip number). Quantity, type, item, and warehouse remain fully immutable --
    /// use <see cref="ReverseTransaction"/> for any correction that affects stock balance.
    /// </summary>
    /// <param name="id">The id of the transaction whose reference metadata should be corrected.</param>
    [HttpPut("transactions/{id:guid}/reference")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CorrectTransactionReference(
        Guid id, [FromBody] CorrectTransactionReferenceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CorrectTransactionReferenceCommand(id, request.NewReferenceNumber, request.NewReasonCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets the current on-hand quantity for an item in a warehouse, derived by summing the ledger.</summary>
    [HttpGet("balance")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBalance([FromQuery] Guid itemId, [FromQuery] Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockBalanceQuery(itemId, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets the On Hand / Reserved / Unavailable / Available breakdown for an item in a warehouse (spec §16.2).</summary>
    [HttpGet("availability")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailability([FromQuery] Guid itemId, [FromQuery] Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockAvailabilityQuery(itemId, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Rebuilds the StockBalance projection from the authoritative ledger (reconciliation). Scope to one item/warehouse or leave both blank for all.</summary>
    [HttpPost("rebuild-stock-balance")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RebuildStockBalance([FromQuery] Guid? itemId, [FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RebuildStockBalanceCommand(itemId, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists current stock balances across items and warehouses.</summary>
    /// <param name="search">Case-insensitive substring match against item code or name.</param>
    /// <param name="excludeZeroBalance">When true (the default), items with zero on-hand quantity are omitted.</param>
    [HttpGet("stock-overview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStockOverview(
        [FromQuery] string? search, [FromQuery] Guid? warehouseId, [FromQuery] bool? excludeZeroBalance,
        CancellationToken cancellationToken)
    {
        var query = new GetStockOverviewQuery(search, warehouseId, excludeZeroBalance ?? true);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reports items whose on-hand quantity has fallen below their configured reorder threshold.</summary>
    [HttpGet("shortages")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWarehouseShortages(
        [FromQuery] Guid? warehouseId, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var query = new GetWarehouseShortagesQuery(warehouseId, search);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reports lots whose expiry date falls within the given window and still have positive on-hand stock.</summary>
    /// <param name="warehouseId">Optional warehouse filter.</param>
    /// <param name="search">Case-insensitive substring match against item code, item name, or lot number.</param>
    /// <param name="withinDays">Size of the expiry window in days from today (default 90).</param>
    /// <param name="cancellationToken"></param>
    [HttpGet("expiring-stock")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExpiringStock(
        [FromQuery] Guid? warehouseId, [FromQuery] string? search, [FromQuery] int withinDays, CancellationToken cancellationToken)
    {
        var query = new GetExpiringStockQuery(warehouseId, search, withinDays == 0 ? 90 : withinDays);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Reports stock valuation per item/warehouse from the maintained weighted-average cost
    /// (<c>ItemCostState</c>), falling back to the last known receipt price only for lines that have
    /// no costed movement yet. The response says which case each line is in: <c>IsApproximate</c> is
    /// true exactly when at least one line is on that fallback. Items with no recorded cost at all
    /// are flagged <c>HasKnownCost=false</c> rather than valued at zero.
    ///
    /// FIFO is not implemented -- <c>CostMethod.Fifo</c> exists in the enum but is never assigned,
    /// and <c>StockLot</c> carries no cost layer.
    /// </summary>
    /// <param name="warehouseId">Optional warehouse filter.</param>
    /// <param name="search">Case-insensitive substring match against item code or name.</param>
    [HttpGet("valuation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStockValuation(
        [FromQuery] Guid? warehouseId, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var query = new GetStockValuationQuery(warehouseId, search);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reports an item's movement history (receipts, issues, adjustments) over a trailing window.</summary>
    /// <param name="monthsBack">Number of months of history to include (default 12).</param>
    [HttpGet("item-analysis")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetItemMovementAnalysis(
        [FromQuery] Guid itemId, [FromQuery] int monthsBack, CancellationToken cancellationToken)
    {
        var query = new GetItemMovementAnalysisQuery(itemId, monthsBack == 0 ? 12 : monthsBack);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Ranks suppliers by their data-derived scorecard (delivery timeliness, order fulfillment
    /// completeness, price consistency), sorted by overall score descending. Suppliers with no
    /// completed order/receipt history sort last with a null overall score, not a fabricated zero.
    /// </summary>
    /// <param name="includeInactive">When true, includes deactivated suppliers in the ranking.</param>
    [HttpGet("supplier-scorecards")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSupplierScorecards([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var query = new ListSupplierScorecardsQuery(includeInactive);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record ReverseTransactionRequest(string ReasonCode);

public sealed record CorrectTransactionReferenceRequest(string? NewReferenceNumber, string? NewReasonCode);
