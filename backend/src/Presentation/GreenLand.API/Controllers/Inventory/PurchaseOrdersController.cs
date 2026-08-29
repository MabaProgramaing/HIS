using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.PurchaseOrders;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.AddPurchaseOrderLine;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.RemovePurchaseOrderLine;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.SubmitPurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrderLine;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages purchase orders through their Draft &#8594; Submitted &#8594; Approved lifecycle, plus receiving
/// progress (PartiallyReceived/Received) driven by goods receipts. A purchase order can only be
/// cancelled from certain states; each lifecycle action enforces valid transitions and rejects the
/// rest.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/purchase-orders")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PurchaseOrdersController(ISender sender) : ControllerBase
{
    /// <summary>Lists purchase orders, optionally filtered by status/supplier/warehouse/search, using cursor pagination.</summary>
    /// <param name="status">Filters to purchase orders in this status.</param>
    /// <param name="search">Case-insensitive substring match against PO number.</param>
    /// <param name="afterId">The <c>id</c> of the last purchase order from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of purchase orders to return (default 20).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] PurchaseOrderStatus? status,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? warehouseId,
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListPurchaseOrdersQuery(status, supplierId, warehouseId, search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single purchase order by id, including its lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPurchaseOrderByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates a new purchase order in Draft status. Each line's ordered quantity is entered either
    /// directly in the item's base unit of measure or in cartons (converted via the item's
    /// units-per-carton factor; fails if the item has none defined), and may include a separate
    /// bonus quantity of free-of-charge stock the supplier is expected to send in addition. Fails if
    /// the supplier, warehouse, or any referenced item does not exist.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Updates the supplier/warehouse header of a Draft purchase order. Fails if the order is not
    /// currently in Draft status -- a Submitted order represents a point-in-time commitment already
    /// potentially in the supplier's hands, so changes require cancelling and recreating it instead.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, UpdatePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds a new line to a Draft purchase order. Fails if the order is not currently in Draft status.</summary>
    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(Guid id, AddPurchaseOrderLineCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PurchaseOrderId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Updates an existing line on a Draft purchase order. Fails if the order is not currently in Draft status.</summary>
    [HttpPut("{id:guid}/lines/{lineId:guid}")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> UpdateLine(
        Guid id, Guid lineId, UpdatePurchaseOrderLineCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PurchaseOrderId || lineId != command.LineId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Removes a line from a Draft purchase order. Fails if the order is not currently in Draft status.</summary>
    [HttpDelete("{id:guid}/lines/{lineId:guid}")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveLine(Guid id, Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemovePurchaseOrderLineCommand(id, lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Submits a Draft purchase order for approval. Fails if the order is not currently in Draft status.</summary>
    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Approves a Submitted purchase order, making it eligible for goods receipts. Fails if the order is not currently Submitted.</summary>
    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApprovePurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cancels a purchase order. Fails if the order's current status does not permit cancellation (e.g. already Received or Cancelled).</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelPurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets commercial terms and source references on a Draft order (spec 6.5).</summary>
    [HttpPut("{id:guid}/terms")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetTerms(Guid id, [FromBody] SetPurchaseOrderTermsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds a promised delivery instalment to a line (spec 6.5).</summary>
    [HttpPost("{id:guid}/delivery-schedules")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddDeliverySchedule(
        Guid id, [FromBody] AddPurchaseOrderDeliveryScheduleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Issues the approved order to the supplier (spec 6.5).</summary>
    [HttpPost("{id:guid}/send")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Send(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendPurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a post-approval change as a numbered amendment, never a silent overwrite (spec 6.5, 34).</summary>
    [HttpPost("{id:guid}/amendments")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendPurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records the supplier's confirmation of quantities and delivery dates (spec 6.6).</summary>
    [HttpPost("{id:guid}/confirmations")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordConfirmation(
        Guid id, [FromBody] RecordSupplierConfirmationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { PurchaseOrderId = id }, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Closes the order; open quantity requires a recorded explanation (spec 34).</summary>
    [HttpPost("{id:guid}/close")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(Guid id, [FromBody] ClosePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { Id = id }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The lifecycle view: open quantities, delivery schedules, amendments, confirmations.</summary>
    [HttpGet("{id:guid}/lifecycle")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLifecycle(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPurchaseOrderLifecycleQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
