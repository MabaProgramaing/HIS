using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

[ApiController]
[Route("api/v{version:apiVersion}/inventory/ledger")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InventoryLedgerController(ISender sender) : ControllerBase
{
    [HttpGet("transactions")]
    public async Task<IActionResult> ListTransactions(
        [FromQuery] Guid? itemId, [FromQuery] Guid? warehouseId, [FromQuery] Guid? afterId, [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListInventoryTransactionsQuery(itemId, warehouseId, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("transactions")]
    [Idempotent]
    public async Task<IActionResult> PostTransaction(PostInventoryTransactionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPost("transactions/{id:guid}/reverse")]
    [Idempotent]
    public async Task<IActionResult> ReverseTransaction(Guid id, [FromBody] ReverseTransactionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReverseInventoryTransactionCommand(id, request.ReasonCode), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpGet("balance")]
    public async Task<IActionResult> GetBalance([FromQuery] Guid itemId, [FromQuery] Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockBalanceQuery(itemId, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("stock-overview")]
    public async Task<IActionResult> GetStockOverview(
        [FromQuery] string? search, [FromQuery] Guid? warehouseId, [FromQuery] bool? excludeZeroBalance,
        CancellationToken cancellationToken)
    {
        var query = new GetStockOverviewQuery(search, warehouseId, excludeZeroBalance ?? true);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("shortages")]
    public async Task<IActionResult> GetWarehouseShortages(
        [FromQuery] Guid? warehouseId, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var query = new GetWarehouseShortagesQuery(warehouseId, search);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("item-analysis")]
    public async Task<IActionResult> GetItemMovementAnalysis(
        [FromQuery] Guid itemId, [FromQuery] int monthsBack, CancellationToken cancellationToken)
    {
        var query = new GetItemMovementAnalysisQuery(itemId, monthsBack == 0 ? 12 : monthsBack);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record ReverseTransactionRequest(string ReasonCode);
