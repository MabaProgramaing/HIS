using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Alerts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// What needs attention in Billing right now (spec §100). Anyone signed in may ask; each section only appears for
/// someone who could open the records behind it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/alerts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AlertsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await sender.Send(new GetBillingAlertsQuery(), cancellationToken)).ToActionResult(this);
}
