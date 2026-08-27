using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Notifications.Commands.MarkNotificationRead;
using GreenLand.Application.Features.Hr.Notifications.Queries.ListMyNotifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>The Notification Engine's self-service surface (spec §102) -- every linked employee's own
/// in-app inbox. Gated by the coarse <c>hr:ess:access</c> permission, same as the rest of ESS.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/notifications")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class NotificationsController(ISender sender) : ControllerBase
{
    [HttpGet("my")]
    public async Task<IActionResult> ListMy([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListMyNotificationsQuery(pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkNotificationReadCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
