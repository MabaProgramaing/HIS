using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.ResolveReceiptDiscrepancy;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.GetGoodsReceiptById;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Records goods receipts against a purchase order. Confirming a receipt is the one place a
/// purchase order's received quantities and the inventory ledger change together: each line
/// advances the PO line's received quantity (moving the PO to PartiallyReceived/Received) and
/// posts a corresponding Receipt transaction to the ledger, inside a single database transaction.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/goods-receipts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class GoodsReceiptsController(ISender sender) : ControllerBase
{
    /// <summary>Lists goods receipts, optionally filtered by a search term, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against receipt number, reference number, or delivery-note number.</param>
    /// <param name="afterId">The <c>id</c> of the last receipt from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of receipts to return (default 20).</param>
    /// <param name="status">Restricts results to one inspection/lifecycle status.</param>
    /// <param name="purchaseOrderId">Restricts results to the receipts booked against one purchase order.</param>
    /// <param name="withOpenDiscrepanciesOnly">When true, returns only receipts with an unresolved discrepancy.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] GoodsReceiptStatus? status,
        [FromQuery] Guid? purchaseOrderId,
        [FromQuery] bool? withOpenDiscrepanciesOnly,
        CancellationToken cancellationToken)
    {
        var query = new ListGoodsReceiptsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, purchaseOrderId, withOpenDiscrepanciesOnly);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single goods receipt by id, including its received batches and any discrepancies.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetGoodsReceiptByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Confirms a goods receipt against a purchase order. Advances each targeted PO line's received
    /// quantity and posts a matching Receipt transaction to the inventory ledger for each line, all
    /// in one transaction. Each line's quantity is entered either directly in the item's base unit
    /// of measure or in cartons (converted via the item's units-per-carton factor; fails if the item
    /// has none defined), and may include a separate bonus quantity of free-of-charge stock. One
    /// purchase-order line may appear on several lines when the delivery arrived split across lots;
    /// their quantities are summed for the over-receipt check. Received stock lands in
    /// PendingInspection, not Available -- quality inspection releases it. Fails if the purchase
    /// order does not exist, if a line does not belong to the specified purchase order, if the same
    /// lot is entered twice for one purchase-order line, or if a purchase-order line's total
    /// quantity would over-receive against its ordered quantity plus its bonus quantity.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateGoodsReceiptCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Records how a receiving discrepancy was settled -- accepted as is, returned, credited, and so
    /// on. This records the commercial outcome only; it does not move stock out of PendingInspection,
    /// which is quality inspection's job. Fails if the receipt or discrepancy does not exist, or if
    /// the discrepancy was already resolved.
    /// </summary>
    [HttpPost("{id:guid}/discrepancies/{discrepancyId:guid}/resolve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ResolveDiscrepancy(
        Guid id, Guid discrepancyId, ResolveDiscrepancyRequest request, CancellationToken cancellationToken)
    {
        var command = new ResolveReceiptDiscrepancyCommand(id, discrepancyId, request.Resolution, request.ResolutionNote);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ResolveDiscrepancyRequest(ReceiptDiscrepancyResolution Resolution, string? ResolutionNote);

    /// <summary>
    /// Voids a goods receipt by posting one reversing Issue transaction per line -- undoing
    /// exactly the Receipt legs that were posted when the receipt was confirmed -- and marking the
    /// receipt Voided and giving the quantity back to the purchase order so the supplier still owes
    /// it. This does not delete the receipt or edit its lines; use it, then re-enter a corrected
    /// receipt, when the wrong quantity or item was recorded. Fails if the receipt does not exist,
    /// is already voided, has been fully inspected (its stock is in circulation -- correct that by
    /// adjustment or supplier return), or if reversing it would drive the received stock status's
    /// balance negative (e.g. the stock was already released, issued, or transferred elsewhere).
    /// </summary>
    [HttpPost("{id:guid}/void")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidGoodsReceiptCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
