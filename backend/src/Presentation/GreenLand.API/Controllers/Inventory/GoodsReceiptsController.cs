using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.GetGoodsReceiptById;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;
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
    /// <param name="search">Case-insensitive substring match against receipt number or reference number.</param>
    /// <param name="afterId">The <c>id</c> of the last receipt from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of receipts to return (default 20).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListGoodsReceiptsQuery(search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single goods receipt by id, including its lines.</summary>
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
    /// has none defined), and may include a separate bonus quantity of free-of-charge stock. Fails
    /// if the purchase order does not exist, if a line does not belong to the specified purchase
    /// order, or if a line's quantity would over-receive against the PO line's ordered quantity plus
    /// its bonus quantity.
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
    /// Voids a Posted goods receipt by posting one reversing Issue transaction per line -- undoing
    /// exactly the Receipt legs that were posted when the receipt was confirmed -- and marking the
    /// receipt Voided. This does not delete the receipt or edit its lines; use it, then re-enter a
    /// corrected receipt, when the wrong quantity or item was recorded. Fails if the receipt does
    /// not exist, is already voided, or reversing it would drive any item's on-hand balance negative
    /// (e.g. some of the received stock was already issued or transferred elsewhere).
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
