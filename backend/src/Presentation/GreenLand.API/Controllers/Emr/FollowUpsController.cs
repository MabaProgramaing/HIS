using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.FollowUps.Commands;
using GreenLand.Application.Features.Emr.FollowUps.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/follow-ups")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class FollowUpsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateFollowUpCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/schedule")]
    public async Task<IActionResult> Schedule(Guid id, [FromBody] ScheduleFollowUpRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new ScheduleFollowUpCommand(id, request.AppointmentReference), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new CompleteFollowUpCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new CancelFollowUpCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Follow-ups due in a date window across patients (the EMR calendar); optionally one provider's.</summary>
    [HttpGet("calendar")]
    public async Task<IActionResult> Calendar(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? responsibleProviderId, CancellationToken cancellationToken)
        => (await sender.Send(new ListFollowUpCalendarQuery(from, to, responsibleProviderId), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListFollowUpsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}

public sealed record ScheduleFollowUpRequest(string AppointmentReference);
