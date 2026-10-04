using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.Appointments.Queries;
using GreenLand.Application.Features.Emr.Appointments.Reminders;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>Outpatient clinic booking: weekly sessions, free slots, the day board and each appointment's lifecycle.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/appointments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AppointmentsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        [FromQuery] Guid? providerId,
        [FromQuery] Guid? departmentItemId,
        [FromQuery] AppointmentStatus? status,
        CancellationToken cancellationToken)
        => (await sender.Send(new ListAppointmentsQuery(from, to, providerId, departmentItemId, status), cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new GetAppointmentQuery(id), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListAppointmentsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpGet("slots")]
    public async Task<IActionResult> Slots(
        [FromQuery] Guid providerId, [FromQuery] DateOnly date, [FromQuery] Guid? departmentItemId, CancellationToken cancellationToken)
        => (await sender.Send(new GetAvailableSlotsQuery(providerId, date, departmentItemId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Book(BookAppointmentCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/reschedule")]
    public async Task<IActionResult> Reschedule(Guid id, [FromBody] RescheduleAppointmentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new RescheduleAppointmentCommand(id, request.StartAt, request.DurationMinutes), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/check-in")]
    public async Task<IActionResult> CheckIn(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] CheckInAppointmentRequest? request, CancellationToken cancellationToken)
        => (await sender.Send(new CheckInAppointmentCommand(id, request?.Priority ?? ClinicQueuePriority.Normal), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelAppointmentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new CancelAppointmentCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/no-show")]
    public async Task<IActionResult> NoShow(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new MarkAppointmentNoShowCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteAppointmentRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new CompleteAppointmentCommand(id, request.EncounterId), cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}/reminders")]
    public async Task<IActionResult> Reminders(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new ListAppointmentRemindersQuery(id), cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/reminders/send")]
    public async Task<IActionResult> SendReminder(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new SendAppointmentReminderCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}/reminders/whatsapp")]
    public async Task<IActionResult> PrepareWhatsApp(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new PrepareWhatsAppReminderQuery(id), cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/reminders/whatsapp")]
    public async Task<IActionResult> RecordWhatsApp(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new RecordWhatsAppReminderCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("reminder-settings")]
    public async Task<IActionResult> ReminderSettings(CancellationToken cancellationToken)
        => (await sender.Send(new GetAppointmentReminderSettingsQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("reminder-settings")]
    public async Task<IActionResult> UpdateReminderSettings(UpdateAppointmentReminderSettingsCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("schedules")]
    public async Task<IActionResult> ListSchedules(
        [FromQuery] Guid? providerId, [FromQuery] Guid? departmentItemId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => (await sender.Send(new ListClinicSchedulesQuery(providerId, departmentItemId, includeInactive), cancellationToken)).ToActionResult(this);

    [HttpPost("schedules")]
    public async Task<IActionResult> CreateSchedule(CreateClinicScheduleCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("schedules/{id:guid}")]
    public async Task<IActionResult> UpdateSchedule(Guid id, [FromBody] UpdateClinicScheduleRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new UpdateClinicScheduleCommand(
            id, request.DepartmentItemId, request.DayOfWeek, request.StartTime, request.EndTime, request.SlotMinutes,
            request.TimeZoneId, request.EffectiveFrom, request.EffectiveTo), cancellationToken)).ToActionResult(this);

    [HttpPut("schedules/{id:guid}/active")]
    public async Task<IActionResult> SetScheduleActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetClinicScheduleActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);
}

public sealed record RescheduleAppointmentRequest(DateTimeOffset StartAt, int? DurationMinutes);

public sealed record CheckInAppointmentRequest(ClinicQueuePriority Priority = ClinicQueuePriority.Normal);

public sealed record CancelAppointmentRequest(Guid ReasonItemId);

public sealed record CompleteAppointmentRequest(Guid EncounterId);

public sealed record UpdateClinicScheduleRequest(
    Guid DepartmentItemId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotMinutes,
    string? TimeZoneId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record SetActiveRequest(bool IsActive);
