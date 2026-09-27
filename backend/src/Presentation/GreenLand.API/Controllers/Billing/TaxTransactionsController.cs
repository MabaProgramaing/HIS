using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxGroupTransaction;
using GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;
using GreenLand.Application.Features.Billing.Tax.Queries.ListTaxTransactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records tax transactions (spec §39) and reports the Tax Summary (spec §41). Recording a
/// transaction posts its own Journal Entry immediately for just the tax amount -- the taxable base
/// itself is assumed already posted elsewhere.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/tax-transactions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class TaxTransactionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListTaxTransactionsQuery(fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records the tax portion of a transaction, posting Dr/Cr the tax amount between the
    /// tax account and a caller-chosen offset account.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Record(RecordTaxTransactionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Applies every member of a tax group to one taxable amount (spec §39 Multiple Taxes/
    /// Compound Taxes) -- each member posts its own independent journal entry, all committed together
    /// or not at all.</summary>
    [HttpPost("group")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordGroup(RecordTaxGroupTransactionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { ids = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Total Output Tax, Total Input Tax, and Net Tax Payable, cumulative from the fiscal
    /// year's start through the given period.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Summary([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTaxSummaryQuery(fiscalPeriodId, companyId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Compares what the Tax module believes it posted per account against that account's
    /// actual cumulative GL balance -- a subledger-to-ledger internal control check, unbounded by
    /// fiscal period.</summary>
    [HttpGet("reconciliation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reconciliation(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTaxReconciliationQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
