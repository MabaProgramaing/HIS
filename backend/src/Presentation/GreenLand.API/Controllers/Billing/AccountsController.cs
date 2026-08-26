using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Accounts.Commands.CreateAccount;
using GreenLand.Application.Features.Billing.Accounts.Commands.ReclassifyAccountCashFlow;
using GreenLand.Application.Features.Billing.Accounts.Commands.SetAccountActive;
using GreenLand.Application.Features.Billing.Accounts.Queries.ListAccounts;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages the Chart of Accounts -- the General Ledger's account hierarchy. Accounts are never
/// hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/accounts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AccountsController(ISender sender) : ControllerBase
{
    /// <summary>Lists accounts, optionally filtered by a code/name search.</summary>
    /// <param name="includeInactive">When true, includes deactivated accounts in the results.</param>
    /// <param name="search">Case-insensitive substring match against account code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAccountsQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new account. The account code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates an account. Deactivated accounts are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetAccountActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    /// <summary>Retags an account's Cash Flow Statement classification (spec §6) -- whether it
    /// represents cash/bank, or which section (Operating/Investing/Financing) its activity belongs
    /// to when paired with a cash movement.</summary>
    [HttpPut("{id:guid}/cash-flow-classification")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ReclassifyCashFlow(Guid id, [FromBody] ReclassifyCashFlowRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReclassifyAccountCashFlowCommand(id, request.IsCashAccount, request.CashFlowCategory), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReclassifyCashFlowRequest(bool IsCashAccount, CashFlowCategory? CashFlowCategory);
}
