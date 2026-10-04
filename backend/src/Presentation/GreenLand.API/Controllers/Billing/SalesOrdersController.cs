using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages sales orders through Draft &#8594; Submitted &#8594; (PendingApproval) &#8594; Confirmed, then Reserved /
/// PartiallyDelivered / Delivered / Invoiced as stock is held, shipped and billed (spec §16, §112, §126,
/// §187) -- the sell-side mirror of purchase orders. Goods are billed from their delivery notes; services
/// straight from the order.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/sales-orders")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SalesOrdersController(ISender sender) : ControllerBase
{
    /// <summary>Lists sales orders, newest first, optionally for one customer or status.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? customerId, [FromQuery] SalesOrderStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSalesOrdersQuery(customerId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>On Hand / Reserved / Available / Incoming for one item in one warehouse (spec §126).</summary>
    [HttpGet("availability")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Availability([FromQuery] Guid itemId, [FromQuery] Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSalesItemAvailabilityQuery(itemId, warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a Draft sales order, priced line by line.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSalesOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Submits a Draft order for approval (a published workflow decides; otherwise it is confirmed inline).</summary>
    [HttpPut("{id:guid}/submit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Submit(Guid id, [FromQuery] bool overrideCreditLimit, [FromQuery] bool overrideSalesControls, CancellationToken cancellationToken) =>
        (await sender.Send(new SubmitSalesOrderCommand(id, overrideCreditLimit, overrideSalesControls), cancellationToken)).ToActionResult(this);

    /// <summary>Confirms a Submitted order and reserves as much of its goods as is available.</summary>
    [HttpPut("{id:guid}/confirm")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Confirm(Guid id, [FromQuery] bool overrideCreditLimit, [FromQuery] bool overrideSalesControls, CancellationToken cancellationToken) =>
        (await sender.Send(new ConfirmSalesOrderCommand(id, overrideCreditLimit, overrideSalesControls), cancellationToken)).ToActionResult(this);

    /// <summary>Reserves whatever of the order's goods is still unheld and now available.</summary>
    [HttpPut("{id:guid}/reserve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reserve(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new ReserveSalesOrderStockCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cancels an order nothing has shipped or been billed against, releasing its reserved stock.</summary>
    [HttpPut("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new CancelSalesOrderCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>"Direct Invoice": drafts a Sales Invoice for the order's not-yet-invoiced services.</summary>
    [HttpPost("{id:guid}/direct-invoice")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> DirectInvoice(Guid id, [FromBody] RaiseInvoiceRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateDirectInvoiceFromSalesOrderCommand(id, request.FiscalPeriodId, request.InvoiceDate, request.AcceptPricingChanges);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RaiseInvoiceRequest(Guid FiscalPeriodId, DateOnly InvoiceDate, bool AcceptPricingChanges = false);
}

/// <summary>
/// Records deliveries against sales orders -- each one issues its goods from stock in the same transaction --
/// and raises the Sales Invoice for a delivery ("Invoice from Delivery", spec §16).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/delivery-notes")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class DeliveryNotesController(ISender sender) : ControllerBase
{
    /// <summary>Lists delivery notes, newest first, optionally for one sales order.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? salesOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListDeliveryNotesQuery(salesOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Delivers against a confirmed order: all open goods when no lines are given, else just those quantities.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateDeliveryNoteCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Takes back a delivery that was not invoiced: its goods return to stock and the order can deliver them again.</summary>
    [HttpPut("{id:guid}/void")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new VoidDeliveryNoteCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Goods sent back after invoicing: back on the shelf, and the returned lines credited off the invoice.</summary>
    [HttpPost("{id:guid}/returns")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Return(Guid id, [FromBody] SalesReturnRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateSalesReturnCommand(id, request.ReturnDate, request.FiscalPeriodId, request.Lines, request.Reason), cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Sales returns, newest first, optionally for one delivery.</summary>
    [HttpGet("returns")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListReturns([FromQuery] Guid? deliveryNoteId, CancellationToken cancellationToken) =>
        (await sender.Send(new ListSalesReturnsQuery(deliveryNoteId), cancellationToken)).ToActionResult(this);

    public sealed record SalesReturnRequest(DateOnly ReturnDate, Guid FiscalPeriodId, IReadOnlyList<SalesReturnLineInput> Lines, string? Reason);

    /// <summary>"Invoice from Delivery": drafts the Sales Invoice for exactly what this delivery shipped.</summary>
    [HttpPost("{id:guid}/invoice")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Invoice(Guid id, [FromBody] SalesOrdersController.RaiseInvoiceRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateInvoiceFromDeliveryCommand(id, request.FiscalPeriodId, request.InvoiceDate, request.AcceptPricingChanges);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
