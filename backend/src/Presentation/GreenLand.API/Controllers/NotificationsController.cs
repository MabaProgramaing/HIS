using GreenLand.API.Extensions;
using GreenLand.Application.Features.Notifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers;

/// <summary>
/// The notification centre (HIS-066): the caller's own inbox across every module -- inventory and
/// pharmacy alerts, workflow tasks, system notices -- the badge the shell polls, mark-read, and the
/// per-category preferences the alert handlers honour. Signed-in is the only requirement: it is
/// one's own inbox. (No SignalR hub exists in this API, so the shell polls every 60 s.)
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/notifications")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class NotificationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? category, [FromQuery] bool unreadOnly, [FromQuery] int pageNumber, [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListMyNotificationsQuery(category, unreadOnly, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 25 : pageSize),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("badge")]
    public async Task<IActionResult> Badge(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyNotificationBadgeQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkNotificationReadCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead([FromQuery] string? category, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkAllNotificationsReadCommand(category), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> Preferences(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyNotificationPreferencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreferences([FromBody] SetNotificationPreferencesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMyNotificationPreferencesCommand(request.Preferences), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record SetNotificationPreferencesRequest(IReadOnlyList<NotificationPreferenceInput> Preferences);
