using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Quotations;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages sales quotations (spec §16, §187 "Quote"): priced by the same Discount Engine as invoices, sent,
/// accepted/rejected/expired, revised as numbered versions, and converted into a Sales Order without
/// re-keying.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/quotations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class QuotationsController(ISender sender) : ControllerBase
{
    /// <summary>Lists quotations (every revision), newest first, optionally for one customer or status.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? customerId, [FromQuery] QuotationStatus? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListQuotationsQuery(customerId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a Draft quotation, priced line by line.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateQuotationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Issues the next revision; the current one becomes Superseded. Omit the lines to re-offer them unchanged.</summary>
    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseQuotationRequest request, CancellationToken cancellationToken)
    {
        var command = new ReviseQuotationCommand(
            id, request.QuotationDate, request.ValidUntil, request.Lines, request.DiscountRuleSetId, request.DiscountType, request.DiscountValue);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ReviseQuotationRequest(
        DateOnly QuotationDate,
        DateOnly ValidUntil,
        IReadOnlyList<SalesInvoiceLineInput>? Lines = null,
        Guid? DiscountRuleSetId = null,
        InvoiceDiscountType? DiscountType = null,
        decimal DiscountValue = 0m);

    /// <summary>Sends a Draft quotation to the customer.</summary>
    [HttpPut("{id:guid}/send")]
    public Task<IActionResult> Send(Guid id, CancellationToken cancellationToken) => Change(id, QuotationAction.Send, cancellationToken);

    /// <summary>Records the customer's acceptance -- refused once the quotation's validity has passed.</summary>
    [HttpPut("{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken) => Change(id, QuotationAction.Accept, cancellationToken);

    [HttpPut("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken) => Change(id, QuotationAction.Reject, cancellationToken);

    /// <summary>Marks a Sent quotation expired once its validity date has passed.</summary>
    [HttpPut("{id:guid}/expire")]
    public Task<IActionResult> Expire(Guid id, CancellationToken cancellationToken) => Change(id, QuotationAction.Expire, cancellationToken);

    [HttpPut("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) => Change(id, QuotationAction.Cancel, cancellationToken);

    /// <summary>Raises a Draft Sales Order from an Accepted quotation, carrying every line over.</summary>
    [HttpPost("{id:guid}/convert-to-order")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ConvertToOrder(Guid id, [FromBody] ConvertToOrderRequest request, CancellationToken cancellationToken)
    {
        var command = new ConvertQuotationToSalesOrderCommand(
            id, request.OrderDate, request.WarehouseId, request.RequestedDeliveryDate, request.AcceptPricingChanges);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ConvertToOrderRequest(
        DateOnly OrderDate, Guid? WarehouseId, DateOnly? RequestedDeliveryDate = null, bool AcceptPricingChanges = false);

    private async Task<IActionResult> Change(Guid id, QuotationAction action, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ChangeQuotationStatusCommand(id, action), cancellationToken);
        return result.ToActionResult(this);
    }
}
