using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Timeline.Queries.GetPatientTimeline;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/patients/{patientId:guid}/timeline")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class TimelineController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        Guid patientId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] string? eventType,
        [FromQuery] string? eventTypePrefix,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new GetPatientTimelineQuery(
            patientId, fromDate, toDate, eventType, eventTypePrefix, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
