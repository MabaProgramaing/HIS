using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Asns;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Advance shipping notices (spec §6.6).
///
/// A supplier says what is coming before it arrives: which order, which lines, how much, on which
/// pallet, and when. The receiving dock then starts from the shipment rather than from an order
/// written months earlier, and corrects the exceptions instead of re-keying the delivery.
///
/// A notice moves no stock and commits nothing on the order. Stock enters on the goods receipt
/// raised from it, into PendingInspection, exactly as it does for an unannounced delivery.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/asns")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AsnsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? purchaseOrderId,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? warehouseId,
        [FromQuery] AdvanceShippingNoticeStatus? status,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAsnsQuery(purchaseOrderId, supplierId, warehouseId, status, search), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAsnQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Opens a draft notice against an approved or sent purchase order, optionally with its lines.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateAsnCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Adds a line to a draft notice. The line must be on the notice's purchase order.</summary>
    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(Guid id, [FromBody] AddAsnLineCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/lines/{lineId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveLine(Guid id, Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveAsnLineCommand(id, lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Commits the notice. Every line is checked against the order here: the line must be on it and
    /// the announced quantity must fit in what is still outstanding after other open notices.
    /// </summary>
    [HttpPost("{id:guid}/announce")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Announce(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AnnounceAsnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The shipment is not coming. Releases nothing on the order — a notice never committed anything there.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelAsnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Raises a goods receipt from what was announced: one receipt line per notice line, into
    /// PendingInspection, linked back to the notice, which becomes Received.
    /// </summary>
    [HttpPost("{id:guid}/receive")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Receive(
        Guid id, [FromBody] CreateGoodsReceiptFromAsnCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GoodsReceiptsController.GetById), "GoodsReceipts",
                new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }
}
