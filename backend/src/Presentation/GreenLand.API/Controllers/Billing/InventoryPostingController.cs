using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.InventoryPosting.Commands.ReplayInventoryCostEvents;
using GreenLand.Application.Features.Billing.InventoryPosting.Queries.ListUnpostedInventoryCostEvents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Inventory movements that never reached the general ledger, and a way to book them once finance has
/// configured what was missing (accounts, currency, exchange rate, open fiscal period).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/inventory-posting")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryPostingController(ISender sender) : ControllerBase
{
    /// <summary>Inventory cost events not yet in the ledger, and how many of them can be replayed.</summary>
    [HttpGet("unposted")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListUnposted([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListUnpostedInventoryCostEventsQuery(limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Books the unposted events that can now be booked. Safe to repeat.</summary>
    [HttpPost("replay")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Replay([FromBody] ReplayRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReplayInventoryCostEventsCommand(request?.MaxEvents ?? 200), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReplayRequest(int? MaxEvents);
}
