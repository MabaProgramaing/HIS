using GreenLand.API.Extensions;
using GreenLand.Application.Features.Workflow.Notifications.Commands.MarkWorkflowNotificationRead;
using GreenLand.Application.Features.Workflow.Notifications.Commands.SetMyNotificationPreference;
using GreenLand.Application.Features.Workflow.Notifications.Queries.GetMyNotificationPreferences;
using GreenLand.Application.Features.Workflow.Notifications.Queries.ListMyWorkflowNotifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/notifications")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowNotificationsController(ISender sender) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> ListMine(
        [FromQuery] bool unreadOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListMyWorkflowNotificationsQuery(
            unreadOnly,
            pageNumber == 0 ? 1 : pageNumber,
            pageSize == 0 ? 25 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkWorkflowNotificationReadCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyNotificationPreferencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreference([FromBody] SetMyNotificationPreferenceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
