using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.Commands.RunCurrencyRevaluation;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.Queries.ListCurrencyRevaluations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Period-End Currency Revaluation (spec §46 Currency Gain/Loss): revalues one account's own
/// foreign-currency exposure against the current exchange rate and posts the Debit-minus-Credit
/// change as an Unrealized FX Gain or Loss. Each (account, currency, period end) combination can
/// only be run once.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/currency-revaluations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CurrencyRevaluationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? accountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCurrencyRevaluationsQuery(accountId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Run(RunCurrencyRevaluationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }
}
