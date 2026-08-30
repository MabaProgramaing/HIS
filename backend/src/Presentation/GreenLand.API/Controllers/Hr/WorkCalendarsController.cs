using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.WorkCalendars.Commands.CreateWorkCalendar;
using GreenLand.Application.Features.Hr.WorkCalendars.Commands.ReviseWorkCalendar;
using GreenLand.Application.Features.Hr.WorkCalendars.Commands.SetWorkCalendarActive;
using GreenLand.Application.Features.Hr.WorkCalendars.Queries.ListWorkCalendars;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/work-calendars")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkCalendarsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkCalendarsQuery(facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWorkCalendarCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseWorkCalendarCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PreviousCalendarId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWorkCalendarActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
