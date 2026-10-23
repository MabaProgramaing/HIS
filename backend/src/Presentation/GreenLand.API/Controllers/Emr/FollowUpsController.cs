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

    /// <summary>Links an appointment already booked for the patient. Booking from the follow-up links it in the same step.</summary>
    [HttpPut("{id:guid}/appointment")]
    public async Task<IActionResult> LinkAppointment(Guid id, [FromBody] LinkFollowUpAppointmentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new LinkFollowUpAppointmentCommand(id, request.AppointmentId), cancellationToken)).ToActionResult(this);

    /// <summary>Replaces the outcome measures to take at the follow-up (an empty list asks for none).</summary>
    [HttpPut("{id:guid}/outcome-measures")]
    public async Task<IActionResult> SetOutcomeMeasures(Guid id, [FromBody] FollowUpOutcomeMeasuresRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetFollowUpOutcomeMeasuresCommand(id, request.InstrumentCodes), cancellationToken)).ToActionResult(this);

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

public sealed record LinkFollowUpAppointmentRequest(Guid AppointmentId);

public sealed record FollowUpOutcomeMeasuresRequest(IReadOnlyList<string> InstrumentCodes);
