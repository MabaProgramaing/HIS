using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Rounding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The Rounding Engine's rules (spec §94): how quantity x price, line and invoice discounts, tax components,
/// exchange rates and currency conversions are rounded. One policy for the system; without one the defaults apply.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/rounding-policy")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RoundingPolicyController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await sender.Send(new GetRoundingPolicyQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Replaces the rules. Drafts priced under the old rules are refused at posting and must be recreated.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Set([FromBody] SetRoundingPolicyCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToActionResult(this);
}
