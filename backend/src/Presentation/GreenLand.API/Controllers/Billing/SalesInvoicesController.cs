using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.VoidSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListCustomerCreditNotes;
using GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;
using GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToSalesInvoice;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages AR sales invoices (spec §16) -- multi-line, with per-line discount and tax. Posting one
/// creates and posts a Journal Entry (Dr Receivable, Cr Revenue per account, Cr Output Tax -- spec
/// §11, §39) and its tax transactions automatically; voiding a Posted invoice reverses that entry
/// rather than editing or deleting anything (spec §157-158).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/sales-invoices")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SalesInvoicesController(ISender sender) : ControllerBase
{
    /// <summary>Lists sales invoices, optionally filtered to one customer, branch or company (the last two
    /// forced to the caller's own assigned data scope where a restriction applies, spec §60).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? customerId, [FromQuery] Guid? branchId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSalesInvoicesQuery(customerId) { BranchId = branchId, CompanyId = companyId }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new Draft invoice. Not yet posted -- see <see cref="Post"/>.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSalesInvoiceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Posts a Draft invoice: creates and posts its Journal Entry (Dr Receivable, Cr Revenue, Cr Output Tax).</summary>
    [HttpPut("{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, [FromQuery] bool overrideCreditLimit, [FromQuery] bool overrideSalesControls, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostSalesInvoiceCommand(id, overrideCreditLimit, overrideSalesControls), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Voids a Posted invoice by reversing its Journal Entry.</summary>
    [HttpPut("{id:guid}/void")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, [FromBody] VoidSalesInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidSalesInvoiceCommand(id, request.VoidDate), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cancels a Draft invoice. A Posted invoice must be voided instead.</summary>
    [HttpPut("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelSalesInvoiceCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record VoidSalesInvoiceRequest(DateOnly VoidDate);

    /// <summary>Issues a Customer Credit Note against a Posted/PartiallyPaid invoice, reducing its
    /// balance without any cash changing hands. Posts its own Journal Entry (Dr the invoice's
    /// revenue account, Cr its receivable account); the invoice's original posting entry is
    /// untouched.</summary>
    [HttpPost("{id:guid}/credit-note")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IssueCreditNote(Guid id, [FromBody] IssueCustomerCreditNoteRequest request, CancellationToken cancellationToken)
    {
        var command = new IssueCustomerCreditNoteCommand(id, request.Amount, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record IssueCustomerCreditNoteRequest(decimal Amount, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Lists every Customer Credit Note issued against one invoice.</summary>
    [HttpGet("{id:guid}/credit-notes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCreditNotes(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCustomerCreditNotesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Undoes a mistakenly-issued Customer Credit Note: reverses its Journal Entry and
    /// rolls back the target invoice's <c>AmountCredited</c>.</summary>
    [HttpPost("credit-notes/{creditNoteId:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CancelCreditNote(Guid creditNoteId, [FromBody] CancelCustomerCreditNoteRequest request, CancellationToken cancellationToken)
    {
        var command = new CancelCustomerCreditNoteCommand(creditNoteId, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CancelCustomerCreditNoteRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Tags (or re-tags, or clears with a null id) which salesperson this invoice's
    /// revenue is attributed to for commission/performance reporting (spec §19).</summary>
    [HttpPut("{id:guid}/salesperson")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignSalesperson(Guid id, [FromBody] AssignSalespersonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignSalespersonToSalesInvoiceCommand(id, request.SalespersonId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AssignSalespersonRequest(Guid? SalespersonId);
}
