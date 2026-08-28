using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;
using GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;
using GreenLand.Application.Features.Billing.PettyCash.Commands.ReplenishPettyCashFund;
using GreenLand.Application.Features.Billing.PettyCash.Commands.SettlePettyCashFund;
using GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashTransactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records Funding, Expense, Replenishment, and Settlement movements against petty cash funds (spec
/// §29). Only Funding/Replenishment/Settlement post a Journal Entry immediately -- an Expense is a
/// voucher that only reaches the GL once a Replenishment reimburses it (imprest system).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/petty-cash-transactions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PettyCashTransactionsController(ISender sender) : ControllerBase
{
    /// <summary>Lists transactions for a single fund, newest first.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid fundId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPettyCashTransactionsQuery(fundId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Puts cash into a fund -- the initial float or a top-up. Posts Dr the fund's GL
    /// account, Cr the caller-chosen source account.</summary>
    [HttpPost("fund")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Fund(FundPettyCashCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Records a voucher for money spent out of the fund. Posts no Journal Entry -- it only
    /// reaches the GL once reimbursed via Replenish.</summary>
    [HttpPost("expense")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Expense(RecordPettyCashExpenseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Tops the fund back up to cover every outstanding expense voucher, posting one
    /// Journal Entry line per distinct expense account.</summary>
    [HttpPost("replenish")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Replenish(ReplenishPettyCashFundCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Closes the fund, returning any remaining cash to a real bank/cash account. Requires
    /// every expense to already be reimbursed.</summary>
    [HttpPost("settle")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Settle(SettlePettyCashFundCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
