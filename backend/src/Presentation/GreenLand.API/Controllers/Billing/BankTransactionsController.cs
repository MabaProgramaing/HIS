using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankWithdrawal;
using GreenLand.Application.Features.Billing.BankTransactions.Queries.ListBankTransactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records Deposits, Withdrawals, and Transfers against bank/cash subledger accounts (spec §30-31
/// Cash/Bank Management). Each posts its own Journal Entry immediately -- recording one is itself
/// the source financial event, the same as a customer/supplier payment.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/bank-transactions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BankTransactionsController(ISender sender) : ControllerBase
{
    /// <summary>Lists transactions for a single bank account, newest first.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid bankAccountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBankTransactionsQuery(bankAccountId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records money coming in from outside the bank/cash subledger. Posts Dr the bank
    /// account's GL account, Cr the caller-chosen offset account.</summary>
    [HttpPost("deposit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Deposit(RecordBankDepositCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Records money leaving to outside the bank/cash subledger. Posts Dr the caller-chosen
    /// offset account, Cr the bank account's GL account.</summary>
    [HttpPost("withdrawal")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Withdrawal(RecordBankWithdrawalCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Moves money between two of the system's own bank accounts. Posts one Journal Entry
    /// and one transaction row on each side.</summary>
    [HttpPost("transfer")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Transfer(RecordBankTransferCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }
}
