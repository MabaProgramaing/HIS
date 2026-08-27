using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Calendar.Queries.GetHrCalendarEvents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Spec §104's centralized HR Calendar -- a single read-only aggregation over the 9 real event
/// sources documented on <see cref="GreenLand.Application.Features.Hr.Calendar.HrCalendarEventCategory"/>.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/calendar")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class HrCalendarController(ISender sender) : ControllerBase
{
    [HttpGet("events")]
    public async Task<IActionResult> GetEvents(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        [FromQuery] Guid? facilityId,
        [FromQuery] string[]? categories,
        CancellationToken cancellationToken)
    {
        var query = new GetHrCalendarEventsQuery(from, to, facilityId, categories);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
