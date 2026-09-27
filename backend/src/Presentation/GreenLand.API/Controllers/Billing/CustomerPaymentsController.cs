using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;
using GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records payments received against Posted/PartiallyPaid sales invoices (spec §78-80 Payment
/// Engine / Payment Allocation). A single payment can be allocated across several of the same
/// customer's invoices at once and posts one Journal Entry (Dr Cash for the total, one Cr
/// Receivable line per allocated invoice), marking each invoice Paid or PartiallyPaid in the
/// same call; there is no separate draft/post step.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/customer-payments")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CustomerPaymentsController(ISender sender) : ControllerBase
{
    /// <summary>Lists customer payments, optionally filtered to one customer.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? customerId, [FromQuery] Guid? branchId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCustomerPaymentsQuery(customerId) { BranchId = branchId, CompanyId = companyId }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a payment, allocated across one or more of a customer's Posted/PartiallyPaid invoices.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(RecordCustomerPaymentCommand command, CancellationToken cancellationToken)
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
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelCustomerPaymentRequest request, CancellationToken cancellationToken)
    {
        var command = new CancelCustomerPaymentCommand(id, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CancelCustomerPaymentRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Records a payment received with no invoice to allocate it against yet -- a deposit,
    /// prepayment, or "on account" credit (spec §80, §13 Available Credit). Posts Dr Cash, Cr the
    /// caller-chosen advance account. Draw it down later against a real invoice via
    /// <see cref="ApplyCredit"/>.</summary>
    [HttpPost("advance")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordAdvance(RecordCustomerAdvanceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Draws down a previously-recorded advance's remaining credit against a real invoice
    /// of the same customer. Posts its own Journal Entry (Dr the advance's account, Cr the invoice's
    /// receivable account); the advance's own original entry is untouched.</summary>
    [HttpPost("{id:guid}/apply-credit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ApplyCredit(Guid id, [FromBody] ApplyCustomerCreditRequest request, CancellationToken cancellationToken)
    {
        var command = new ApplyCustomerCreditCommand(id, request.SalesInvoiceId, request.Amount, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ApplyCustomerCreditRequest(Guid SalesInvoiceId, decimal Amount, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Pays a previously-recorded advance's remaining credit back out as cash instead of
    /// ever applying it to an invoice (spec §81 Refund Engine). Posts its own Journal Entry (Dr the
    /// advance's account, Cr the caller-chosen cash account); the advance's own original entry is
    /// untouched.</summary>
    [HttpPost("{id:guid}/refund-credit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RefundCredit(Guid id, [FromBody] RefundCustomerCreditRequest request, CancellationToken cancellationToken)
    {
        var command = new RefundCustomerCreditCommand(id, request.Amount, request.CashAccountId, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RefundCustomerCreditRequest(decimal Amount, Guid CashAccountId, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);
}
