using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Service routing and after-hours working (spec §4, §14; HIS-091): the rules that decide which
/// pharmacy an order belongs to, a way to try one before it goes live, and the report of what
/// happened while a location was closed.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/routing")]
public sealed class PharmacyRoutingController(ISender sender) : ControllerBase
{
    [HttpGet("rules")]
    public async Task<IActionResult> Rules([FromQuery] Guid? facilityId, [FromQuery] bool activeOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RoutingRulesQuery(facilityId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("rules")]
    public async Task<IActionResult> SaveRule(SaveRoutingRuleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("rules/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateRule(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateRoutingRuleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Tries the rules against a hypothetical order and changes nothing.</summary>
    [HttpPost("test")]
    public async Task<IActionResult> Test(TestRoutingQuery query, CancellationToken cancellationToken)
    {
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sends an order through the rules again.</summary>
    [HttpPost("orders/{pharmacyOrderId:guid}/reroute")]
    public async Task<IActionResult> Reroute(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RerouteOrderCommand(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>What happened while a location was closed.</summary>
    [HttpGet("after-hours")]
    public async Task<IActionResult> AfterHours(
        [FromQuery] int days,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] AfterHoursAction? action,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AfterHoursReportQuery(days <= 0 ? 30 : days, pharmacyLocationId, action), cancellationToken);

        return result.ToActionResult(this);
    }
}
