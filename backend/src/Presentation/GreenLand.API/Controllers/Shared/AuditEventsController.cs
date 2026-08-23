using GreenLand.API.Extensions;
using GreenLand.Application.Features.Shared.Audit.Queries.GetAuditEvents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/audit-events")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AuditEventsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? eventType,
        [FromQuery] Guid? actorUserId,
        [FromQuery] Guid? subjectUserId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new GetAuditEventsQuery(
            eventType, actorUserId, subjectUserId,
            pageNumber == 0 ? 1 : pageNumber,
            pageSize == 0 ? 50 : pageSize);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
