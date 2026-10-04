using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Companies;
using GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;
using GreenLand.Application.Features.Billing.BankAccounts.Commands.SetBankAccountActive;
using GreenLand.Application.Features.Billing.BankAccounts.Queries.ListBankAccounts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages bank/cash subledger accounts (spec §31 Bank Management), each linked to a GL
/// <c>Account</c> that carries its balance. Bank accounts are never hard-deleted; use
/// <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/bank-accounts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BankAccountsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBankAccountsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new bank account, linked to an existing active, posting, cash-flagged GL account.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateBankAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a bank account.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetBankAccountActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Moves it to a group company, or out of any with null; later postings carry that company.</summary>
    [HttpPut("{id:guid}/company")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignCompany(Guid id, [FromBody] AssignCompanyRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new AssignBankAccountCompanyCommand(id, request.CompanyId), cancellationToken)).ToActionResult(this);

    public sealed record AssignCompanyRequest(Guid? CompanyId);

    public sealed record SetActiveRequest(bool IsActive);
}
