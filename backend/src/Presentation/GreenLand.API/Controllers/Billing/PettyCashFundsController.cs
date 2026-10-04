using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Companies;
using GreenLand.Application.Features.Billing.PettyCash.Commands.CreatePettyCashFund;
using GreenLand.Application.Features.Billing.PettyCash.Commands.SetPettyCashFundActive;
using GreenLand.Application.Features.Billing.PettyCash.Queries.GetPettyCashFundBalance;
using GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashFunds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages imprest petty cash funds (spec §29 Petty Cash), each linked to a GL account that carries
/// its balance. Funds are never hard-deleted; use <see cref="SetActive"/> or
/// <c>SettlePettyCashFundCommand</c> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/petty-cash-funds")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PettyCashFundsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPettyCashFundsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new petty cash fund, linked to an active, posting, cash-flagged GL account.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePettyCashFundCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a fund.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPettyCashFundActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Moves it to a group company, or out of any with null; later postings carry that company.</summary>
    [HttpPut("{id:guid}/company")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AssignCompany(Guid id, [FromBody] AssignCompanyRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new AssignPettyCashFundCompanyCommand(id, request.CompanyId), cancellationToken)).ToActionResult(this);

    public sealed record AssignCompanyRequest(Guid? CompanyId);

    public sealed record SetActiveRequest(bool IsActive);

    /// <summary>The fund's current cash-on-hand balance, derived from its own transaction ledger.</summary>
    [HttpGet("{id:guid}/balance")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBalance(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPettyCashFundBalanceQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(new { balance = result.Value }) : result.ToActionResult(this);
    }
}
