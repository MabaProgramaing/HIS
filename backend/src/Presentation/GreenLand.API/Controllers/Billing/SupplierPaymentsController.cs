using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RefundSupplierCredit;
using GreenLand.Application.Features.Billing.SupplierPayments.Queries.ListSupplierPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records payments made against Posted purchase invoices -- the AP mirror of
/// <see cref="CustomerPaymentsController"/>.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/supplier-payments")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierPaymentsController(ISender sender) : ControllerBase
{
    /// <summary>Lists supplier payments, optionally filtered to one supplier.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? supplierId, [FromQuery] Guid? branchId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSupplierPaymentsQuery(supplierId) { BranchId = branchId, CompanyId = companyId }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a payment, allocated across one or more of a supplier's Posted/PartiallyPaid invoices.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(RecordSupplierPaymentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Cancels a mistakenly-recorded payment: reverses its journal entry and rolls back the
    /// amount paid on every invoice it was allocated against. Not a refund -- no money is modeled as
    /// leaving the business, this only corrects a recording mistake.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelSupplierPaymentRequest request, CancellationToken cancellationToken)
    {
        var command = new CancelSupplierPaymentCommand(id, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CancelSupplierPaymentRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Records a payment made with no invoice to allocate it against yet -- a supplier
    /// advance (spec §14). Posts Dr the caller-chosen advance account, Cr Cash. Draw it down later
    /// against a real invoice via <see cref="ApplyCredit"/>.</summary>
    [HttpPost("advance")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordAdvance(RecordSupplierAdvanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Draws down a previously-recorded advance's remaining credit against a real invoice
    /// of the same supplier. Posts its own Journal Entry (Dr the invoice's payable account, Cr the
    /// advance's account); the advance's own original entry is untouched.</summary>
    [HttpPost("{id:guid}/apply-credit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ApplyCredit(Guid id, [FromBody] ApplySupplierCreditRequest request, CancellationToken cancellationToken)
    {
        var command = new ApplySupplierCreditCommand(id, request.PurchaseInvoiceId, request.Amount, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ApplySupplierCreditRequest(Guid PurchaseInvoiceId, decimal Amount, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Mirrors <see cref="CustomerPaymentsController.RefundCredit"/> for the AP side.</summary>
    [HttpPost("{id:guid}/refund-credit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RefundCredit(Guid id, [FromBody] RefundSupplierCreditRequest request, CancellationToken cancellationToken)
    {
        var command = new RefundSupplierCreditCommand(id, request.Amount, request.CashAccountId, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RefundSupplierCreditRequest(decimal Amount, Guid CashAccountId, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);
}
