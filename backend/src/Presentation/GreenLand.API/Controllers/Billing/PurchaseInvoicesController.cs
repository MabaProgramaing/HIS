using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelPurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelSupplierDebitNote;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.OverridePurchaseInvoiceMatch;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.VoidPurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListSupplierDebitNotes;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListUnlinkedPurchaseInvoiceReferences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages AP purchase invoices (spec §14) -- multi-line, with per-line discount and tax. Posting one
/// creates and posts a Journal Entry (Dr Expense or GRNI per account, Dr Input Tax, Cr Payable -- spec
/// §11, §39) and its tax transactions automatically; voiding a Posted invoice reverses that entry
/// rather than editing or deleting anything (spec §157-158).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/purchase-invoices")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PurchaseInvoicesController(ISender sender) : ControllerBase
{
    /// <summary>Lists purchase invoices, optionally filtered to one supplier, branch or company (the last two
    /// forced to the caller's own assigned data scope where a restriction applies, spec §60).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? supplierId, [FromQuery] Guid? branchId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPurchaseInvoicesQuery(supplierId) { BranchId = branchId, CompanyId = companyId }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new Draft invoice. Not yet posted -- see <see cref="Post"/>.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePurchaseInvoiceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Lists Inventory's own three-way-match records that no purchase invoice has linked
    /// yet -- what to pick from before calling <see cref="LinkGoodsReceipt"/>.</summary>
    [HttpGet("unlinked-goods-receipts")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListUnlinkedGoodsReceipts(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListUnlinkedPurchaseInvoiceReferencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Links a Draft invoice to the Inventory-side three-way-match record for the goods
    /// receipt it invoices -- repoints the invoice's debit side at the Goods-Received-Not-Invoiced
    /// account instead of a plain expense account, so posting clears that receipt's accrual.</summary>
    [HttpPut("{id:guid}/link-goods-receipt")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> LinkGoodsReceipt(Guid id, [FromBody] LinkGoodsReceiptRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LinkPurchaseInvoiceToGoodsReceiptCommand(id, request.PurchaseInvoiceReferenceId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Accepts a three-way-match variance so the invoice may post. Needs its own permission, and cannot be
    /// done by whoever created the invoice.
    /// </summary>
    [HttpPut("{id:guid}/override-match")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status403Forbidden, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> OverrideMatch(Guid id, [FromBody] OverrideMatchRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new OverridePurchaseInvoiceMatchCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record LinkGoodsReceiptRequest(Guid PurchaseInvoiceReferenceId);

    /// <summary>Links a Draft freight/customs/insurance invoice to the posted landed cost whose third-party charges it
    /// bills, so posting it clears that accrual. With no landed cost given, the matching one is found automatically.</summary>
    [HttpPut("{id:guid}/link-landed-cost")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> LinkLandedCost(Guid id, [FromBody] LinkLandedCostRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GreenLand.Application.Features.Billing.LandedCosts.LinkPurchaseInvoiceToLandedCostCommand(id, request.LandedCostAllocationId), cancellationToken);
        return result.IsSuccess ? Ok(new { landedCostAllocationId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record LinkLandedCostRequest(Guid? LandedCostAllocationId);

    public sealed record OverrideMatchRequest(string Reason);

    /// <summary>Posts a Draft invoice: creates and posts its Journal Entry (Dr Expense, Dr Input Tax, Cr Payable).</summary>
    [HttpPut("{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostPurchaseInvoiceCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Voids a Posted invoice by reversing its Journal Entry.</summary>
    [HttpPut("{id:guid}/void")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, [FromBody] VoidPurchaseInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidPurchaseInvoiceCommand(id, request.VoidDate), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cancels a Draft invoice. A Posted invoice must be voided instead.</summary>
    [HttpPut("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelPurchaseInvoiceCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record VoidPurchaseInvoiceRequest(DateOnly VoidDate);

    /// <summary>Mirrors <see cref="SalesInvoicesController.IssueCreditNote"/> for the AP side (a
    /// Supplier Debit Note): Dr the invoice's payable account, Cr its expense account.</summary>
    [HttpPost("{id:guid}/debit-note")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IssueDebitNote(Guid id, [FromBody] IssueSupplierDebitNoteRequest request, CancellationToken cancellationToken)
    {
        var command = new IssueSupplierDebitNoteCommand(id, request.Amount, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record IssueSupplierDebitNoteRequest(decimal Amount, Guid FiscalPeriodId, DateOnly EntryDate, string? Description);

    /// <summary>Mirrors <see cref="SalesInvoicesController.ListCreditNotes"/> for the AP side.</summary>
    [HttpGet("{id:guid}/debit-notes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDebitNotes(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSupplierDebitNotesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Mirrors <see cref="SalesInvoicesController.CancelCreditNote"/> for the AP side.</summary>
    [HttpPost("debit-notes/{debitNoteId:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CancelDebitNote(Guid debitNoteId, [FromBody] CancelSupplierDebitNoteRequest request, CancellationToken cancellationToken)
    {
        var command = new CancelSupplierDebitNoteCommand(debitNoteId, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CancelSupplierDebitNoteRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);
}
