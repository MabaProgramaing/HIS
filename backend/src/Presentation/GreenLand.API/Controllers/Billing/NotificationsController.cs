using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Notifications;
using GreenLand.Application.Features.Billing.Notifications.Commands.MarkMyNotificationsRead;
using GreenLand.Application.Features.Billing.Notifications.Commands.RunBillingNotifications;
using GreenLand.Application.Features.Billing.Notifications.Commands.SetMyNotificationPreferences;
using GreenLand.Application.Features.Billing.Notifications.Queries.GetMyNotificationPreferences;
using GreenLand.Application.Features.Billing.Notifications.Queries.ListMyNotifications;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The Billing notification engine (spec §100-101): each person's inbox and their choices of what to be told and where.
/// Everything here is the caller's own -- there is no way to read or change another person's -- except running the engine.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/notifications")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class NotificationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int limit = 50, [FromQuery] bool unreadOnly = false, [FromQuery] bool allChannels = false, CancellationToken cancellationToken = default) =>
        (await sender.Send(new ListMyNotificationsQuery(limit, unreadOnly, allChannels), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new MarkMyNotificationsReadCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("read-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken) =>
        (await sender.Send(new MarkMyNotificationsReadCommand(null), cancellationToken)).ToActionResult(this);

    [HttpGet("preferences")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPreferences(CancellationToken cancellationToken) =>
        (await sender.Send(new GetMyNotificationPreferencesQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("preferences")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetPreferences([FromBody] SetPreferencesRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetMyNotificationPreferencesCommand(request.Preferences, request.Language), cancellationToken)).ToActionResult(this);

    /// <summary>Runs the engine now rather than at the next daily run. Nobody is told twice in a day.</summary>
    [HttpPost("run")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Run(CancellationToken cancellationToken) =>
        (await sender.Send(new RunBillingNotificationsCommand(), cancellationToken)).ToActionResult(this);

    public sealed record SetPreferencesRequest(IReadOnlyList<NotificationPreferenceInput> Preferences, string? Language);
}
