using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.ExchangeRates.Commands.CreateExchangeRate;
using GreenLand.Application.Features.Billing.ExchangeRates.Queries.ListExchangeRates;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages exchange rates: how many units of the base currency one unit of another currency is
/// worth, effective from a given date (spec §45). Rates are never edited or deleted -- correcting
/// one means recording a new rate with a later effective date.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/exchange-rates")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ExchangeRatesController(ISender sender) : ControllerBase
{
    /// <summary>Lists exchange rates, optionally filtered to one currency, newest first.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? currencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListExchangeRatesQuery(currencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a new exchange rate. Fails if a rate for that currency and date already exists.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateExchangeRateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
