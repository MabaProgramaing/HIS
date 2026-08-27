using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Integration.Queries.ListIntegrationMessages;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Read-only monitoring surface for the Integration Hub (spec §137) -- the durable log every
/// wired-up HR domain event handler writes to under <c>Features/Hr/Integration/EventHandlers</c>.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/integration-hub")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class IntegrationHubController(ISender sender) : ControllerBase
{
    [HttpGet("messages")]
    public async Task<IActionResult> ListMessages(
        [FromQuery] string? eventType,
        [FromQuery] IntegrationMessageStatus? status,
        [FromQuery] Guid? correlationId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ListIntegrationMessagesQuery(eventType, status, correlationId, fromDate, toDate, pageNumber, pageSize), cancellationToken);

        return result.ToActionResult(this);
    }
}
