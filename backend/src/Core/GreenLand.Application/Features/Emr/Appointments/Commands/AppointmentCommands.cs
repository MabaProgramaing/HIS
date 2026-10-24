using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Emr.FollowUps.Commands;
using GreenLand.Application.Features.Emr.Queue;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Appointments.Commands;

/// <summary>
/// Books a patient with a provider. <paramref name="StartAt"/> must be one of the provider's clinic slots
/// when a clinic session runs that day; on a day with no session it is an extra booking of
/// <paramref name="DurationMinutes"/> (default 15).
/// </summary>
public sealed record BookAppointmentCommand(
    Guid PatientId,
    Guid ProviderId,
    Guid DepartmentItemId,
    DateTimeOffset StartAt,
    int? DurationMinutes = null,
    Guid? ReasonItemId = null,
    string? Notes = null,
    Guid? FollowUpId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed record RescheduleAppointmentCommand(Guid Id, DateTimeOffset StartAt, int? DurationMinutes = null)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed record CheckInAppointmentCommand(Guid Id, ClinicQueuePriority Priority = ClinicQueuePriority.Normal)
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed record CancelAppointmentCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed record MarkAppointmentNoShowCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

/// <summary>The visit this appointment led to was opened; links it and closes the appointment.</summary>
public sealed record CompleteAppointmentCommand(Guid Id, Guid EncounterId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed class BookAppointmentCommandValidator : AbstractValidator<BookAppointmentCommand>
{
    public BookAppointmentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ProviderId).NotEmpty();
        RuleFor(x => x.DepartmentItemId).NotEmpty();
        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(ClinicSchedule.MinSlotMinutes, ClinicSchedule.MaxSlotMinutes)
            .When(x => x.DurationMinutes.HasValue);
        RuleFor(x => x.ReasonItemId).NotEqual(Guid.Empty).When(x => x.ReasonItemId.HasValue);
        RuleFor(x => x.Notes).MaximumLength(Appointment.MaxNotesLength);
    }
}

public sealed class RescheduleAppointmentCommandValidator : AbstractValidator<RescheduleAppointmentCommand>
{
    public RescheduleAppointmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(ClinicSchedule.MinSlotMinutes, ClinicSchedule.MaxSlotMinutes)
            .When(x => x.DurationMinutes.HasValue);
    }
}

public sealed class CancelAppointmentCommandValidator : AbstractValidator<CancelAppointmentCommand>
{
    public CancelAppointmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
    }
}

public sealed class CompleteAppointmentCommandValidator : AbstractValidator<CompleteAppointmentCommand>
{
    public CompleteAppointmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
    }
}

/// <summary>Where an appointment lands, and whether anything already holds that time.</summary>
internal static class AppointmentBooking
{
    public const int DefaultDurationMinutes = 15;

    /// <summary>A few minutes' grace so a slot that has just begun can still be booked for a walk-in.</summary>
    private static readonly TimeSpan PastGrace = TimeSpan.FromMinutes(5);

    public static readonly AppointmentStatus[] HoldingStatuses =
        [AppointmentStatus.Booked, AppointmentStatus.CheckedIn, AppointmentStatus.Completed];

    public sealed record Placement(DateTimeOffset StartAt, DateTimeOffset EndAt, DateOnly ClinicDate, Guid? ClinicScheduleId);

    public static async Task<Result<Placement>> PlaceAsync(
        IApplicationDbContext dbContext,
        IDateTimeProvider clock,
        Guid providerId,
        Guid departmentItemId,
        DateTimeOffset startAt,
        int? durationMinutes,
        CancellationToken cancellationToken)
    {
        if (startAt < clock.UtcNow - PastGrace)
            return Result.Failure<Placement>(Error.Validation("Appointment.InPast", "An appointment cannot be booked in the past."));

        var schedules = await dbContext.ClinicSchedules.AsNoTracking()
            .Where(s => s.ProviderId == providerId && s.IsActive)
            .ToListAsync(cancellationToken);

        var sessionRunsThatDay = false;

        foreach (var schedule in schedules)
        {
            var localDate = ClinicClock.LocalDate(startAt, schedule.TimeZoneId);

            if (!schedule.RunsOn(localDate))
                continue;

            sessionRunsThatDay = true;
            var slot = schedule.SlotsOn(localDate).FirstOrDefault(s => s.Start == startAt);

            if (slot == default)
                continue;

            if (schedule.DepartmentItemId != departmentItemId)
                return Result.Failure<Placement>(Error.Validation(
                    "Appointment.WrongDepartment", $"That slot belongs to this provider's {schedule.Department} clinic."));

            return Result.Success(new Placement(slot.Start, slot.End, localDate, schedule.Id));
        }

        // The provider holds clinic that day but this is not one of its slots: booking it would put a
        // patient between two others, or outside the hours the clinic actually runs.
        if (sessionRunsThatDay)
            return Result.Failure<Placement>(Error.Validation(
                "Appointment.NotASlot", "That time is not one of this provider's clinic slots for the day."));

        var end = startAt.AddMinutes(durationMinutes ?? DefaultDurationMinutes);
        return Result.Success(new Placement(startAt, end, ClinicClock.LocalDate(startAt), null));
    }

    /// <summary>The first thing that already holds this provider's or this patient's time, if any.</summary>
    public static async Task<Error?> ConflictAsync(
        IApplicationDbContext dbContext,
        Guid providerId,
        Guid patientId,
        DateTimeOffset startAt,
        DateTimeOffset endAt,
        Guid? excludeId,
        CancellationToken cancellationToken)
    {
        // Narrowed in SQL by clinic day (a day either side covers any time zone), compared in memory:
        // DateTimeOffset comparisons do not translate on every provider this code runs against.
        var fromDay = DateOnly.FromDateTime(startAt.UtcDateTime).AddDays(-1);
        var toDay = DateOnly.FromDateTime(endAt.UtcDateTime).AddDays(1);

        var nearby = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.Id != excludeId
                && (a.ProviderId == providerId || a.PatientId == patientId)
                && HoldingStatuses.Contains(a.Status)
                && a.ClinicDate >= fromDay
                && a.ClinicDate <= toDay)
            .Select(a => new { a.ProviderId, a.PatientId, a.StartAt, a.EndAt })
            .ToListAsync(cancellationToken);

        var overlapping = nearby.Where(a => a.StartAt < endAt && a.EndAt > startAt).ToList();

        if (overlapping.Any(a => a.ProviderId == providerId))
            return SlotTaken;

        if (overlapping.Any(a => a.PatientId == patientId))
            return Error.Conflict("Appointment.PatientBusy", "This patient already has an appointment at that time.");

        return null;
    }

    public static readonly Error SlotTaken = Error.Conflict("Appointment.SlotTaken", "That slot has just been taken. Choose another time.");

    public static Error NotFound(Guid id) => Error.NotFound("Appointment.NotFound", $"Appointment '{id}' was not found.");

    public static Error InvalidStatus(string message) => Error.Conflict("Appointment.InvalidStatus", message);
}

public sealed class BookAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<BookAppointmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(BookAppointmentCommand request, CancellationToken cancellationToken)
    {
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.PatientId)
            .Select(p => new { p.IsActive, p.IsDeceased })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        if (patient.IsDeceased || !patient.IsActive)
            return Result.Failure<Guid>(Error.Validation("Appointment.PatientInactive", "Appointments cannot be booked for an inactive or deceased patient."));

        var providerActive = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.ProviderId && u.IsActive, cancellationToken);

        if (!providerActive)
            return Result.Failure<Guid>(Error.Validation("Appointment.InvalidProvider", "The provider is not an active user."));

        var department = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.DepartmentItemId, "department", cancellationToken);

        if (department.IsFailure)
            return Result.Failure<Guid>(department.FirstError);

        string? reason = null;
        if (request.ReasonItemId is { } reasonItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, reasonItemId, "visit-reason", cancellationToken);

            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);

            reason = resolved.Value;
        }

        var placement = await AppointmentBooking.PlaceAsync(
            dbContext, clock, request.ProviderId, request.DepartmentItemId, request.StartAt, request.DurationMinutes, cancellationToken);

        if (placement.IsFailure)
            return Result.Failure<Guid>(placement.FirstError);

        var slot = placement.Value;

        if (await AppointmentBooking.ConflictAsync(
                dbContext, request.ProviderId, request.PatientId, slot.StartAt, slot.EndAt, null, cancellationToken) is { } conflict)
            return Result.Failure<Guid>(conflict);

        var appointment = Appointment.Book(
            request.PatientId, request.ProviderId, request.DepartmentItemId, department.Value,
            slot.StartAt, slot.EndAt, slot.ClinicDate, slot.ClinicScheduleId, request.ReasonItemId, reason, request.Notes);

        await unitOfWork.Repository<Appointment>().AddAsync(appointment, cancellationToken);

        // Booked from a follow-up: the follow-up is scheduled by this appointment, in the same save.
        if (request.FollowUpId is { } followUpId)
        {
            var followUp = await dbContext.FollowUps.FirstOrDefaultAsync(f => f.Id == followUpId, cancellationToken);

            if (followUp is null || followUp.PatientId != request.PatientId)
                return Result.Failure<Guid>(Error.Validation("Appointment.InvalidFollowUp", "The follow-up is not this patient's."));

            try
            {
                followUp.LinkAppointment(appointment.Id);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Conflict("FollowUp.InvalidStatus", ex.Message));
            }

            unitOfWork.Repository<FollowUp>().Update(followUp);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // Another desk booked the same slot between the overlap check and this save.
            return Result.Failure<Guid>(AppointmentBooking.SlotTaken);
        }

        return Result.Success(appointment.Id);
    }
}

public sealed class RescheduleAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<RescheduleAppointmentCommand, Result>
{
    public async Task<Result> Handle(RescheduleAppointmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Appointment>();
        var appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (appointment is null)
            return Result.Failure(AppointmentBooking.NotFound(request.Id));

        if (appointment.Status != AppointmentStatus.Booked)
            return Result.Failure(AppointmentBooking.InvalidStatus($"Only a booked appointment can be moved; this one is {appointment.Status}."));

        var placement = await AppointmentBooking.PlaceAsync(
            dbContext, clock, appointment.ProviderId, appointment.DepartmentItemId, request.StartAt, request.DurationMinutes, cancellationToken);

        if (placement.IsFailure)
            return Result.Failure(placement.FirstError);

        var slot = placement.Value;

        if (await AppointmentBooking.ConflictAsync(
                dbContext, appointment.ProviderId, appointment.PatientId, slot.StartAt, slot.EndAt, appointment.Id, cancellationToken) is { } conflict)
            return Result.Failure(conflict);

        appointment.Reschedule(slot.StartAt, slot.EndAt, slot.ClinicDate, slot.ClinicScheduleId);
        repository.Update(appointment);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure(AppointmentBooking.SlotTaken);
        }

        return Result.Success();
    }
}

public sealed class CheckInAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CheckInAppointmentCommand, Result<int>>
{
    public async Task<Result<int>> Handle(CheckInAppointmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Appointment>();
        var appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (appointment is null)
            return Result.Failure<int>(AppointmentBooking.NotFound(request.Id));

        if (appointment.Status != AppointmentStatus.Booked)
            return Result.Failure<int>(AppointmentBooking.InvalidStatus($"Only a booked appointment can be checked in; this one is {appointment.Status}."));

        var timeZoneId = appointment.ClinicScheduleId is { } scheduleId
            ? await dbContext.ClinicSchedules.AsNoTracking().Where(s => s.Id == scheduleId).Select(s => s.TimeZoneId).FirstOrDefaultAsync(cancellationToken)
            : null;

        // Arrival is a same-day event: a patient checked in for tomorrow would sit in today's queue.
        if (ClinicClock.LocalDate(clock.UtcNow, timeZoneId) != appointment.ClinicDate)
            return Result.Failure<int>(Error.Validation("Appointment.NotToday", "A patient can only be checked in on the day of the appointment."));

        // Arrival puts the patient in the doctor's queue; the ticket is the queue number they are called by.
        for (var attempt = 1; ; attempt++)
        {
            var now = clock.UtcNow;
            var queueNumber = await ClinicQueue.NextTicketAsync(dbContext, appointment.ProviderId, appointment.ClinicDate, cancellationToken);
            appointment.CheckIn(now, queueNumber);
            repository.Update(appointment);

            await unitOfWork.Repository<ClinicQueueEntry>().AddAsync(
                ClinicQueueEntry.Join(
                    appointment.ClinicDate, appointment.ProviderId, appointment.DepartmentItemId, appointment.Department,
                    appointment.PatientId, queueNumber, now, request.Priority, appointment.Id, appointment.StartAt),
                cancellationToken);

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Success(queueNumber);
            }
            catch (UniqueConstraintViolationException) when (attempt < ClinicQueue.TicketAttempts)
            {
                // Another desk took the same ticket at the same moment (or checked this patient in): start over.
                dbContext.DetachAllTracked();
                appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

                if (appointment is null || appointment.Status != AppointmentStatus.Booked)
                    return Result.Failure<int>(AppointmentBooking.InvalidStatus("The appointment was checked in at another desk."));
            }
        }
    }
}

public sealed class CancelAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CancelAppointmentCommand, Result>
{
    public async Task<Result> Handle(CancelAppointmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Appointment>();
        var appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (appointment is null)
            return Result.Failure(AppointmentBooking.NotFound(request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
            dbContext, request.ReasonItemId, "reason-appointment-cancellation", cancellationToken);

        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            appointment.Cancel(request.ReasonItemId, reason.Value, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(AppointmentBooking.InvalidStatus(ex.Message));
        }

        repository.Update(appointment);
        await FollowUpAppointments.ReleaseForAppointmentAsync(dbContext, unitOfWork, appointment.Id, cancellationToken);

        // Cancelled after arrival: the patient leaves the waiting room's queue too.
        var entry = await dbContext.ClinicQueueEntries.FirstOrDefaultAsync(e => e.AppointmentId == appointment.Id, cancellationToken);

        if (entry is { Status: ClinicQueueStatus.Waiting or ClinicQueueStatus.Called or ClinicQueueStatus.Skipped })
        {
            entry.Leave(clock.UtcNow);
            unitOfWork.Repository<ClinicQueueEntry>().Update(entry);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class MarkAppointmentNoShowCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<MarkAppointmentNoShowCommand, Result>
{
    public async Task<Result> Handle(MarkAppointmentNoShowCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Appointment>();
        var appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (appointment is null)
            return Result.Failure(AppointmentBooking.NotFound(request.Id));

        try
        {
            appointment.MarkNoShow(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(AppointmentBooking.InvalidStatus(ex.Message));
        }

        repository.Update(appointment);
        await FollowUpAppointments.ReleaseForAppointmentAsync(dbContext, unitOfWork, appointment.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class CompleteAppointmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CompleteAppointmentCommand, Result>
{
    public async Task<Result> Handle(CompleteAppointmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Appointment>();
        var appointment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (appointment is null)
            return Result.Failure(AppointmentBooking.NotFound(request.Id));

        var encounterIsThePatients = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == appointment.PatientId, cancellationToken);

        if (!encounterIsThePatients)
            return Result.Failure(Error.Validation("Appointment.InvalidEncounter", "The visit does not exist for this appointment's patient."));

        var now = clock.UtcNow;

        try
        {
            appointment.Complete(request.EncounterId, now);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(AppointmentBooking.InvalidStatus(ex.Message));
        }

        repository.Update(appointment);
        await FollowUpAppointments.CompleteForAppointmentAsync(dbContext, unitOfWork, appointment.Id, now, cancellationToken);

        // The visit opened: in the queue the patient is now with the doctor, against that visit.
        var entry = await dbContext.ClinicQueueEntries.FirstOrDefaultAsync(e => e.AppointmentId == appointment.Id, cancellationToken);

        if (entry is not null)
        {
            if (entry.Status is ClinicQueueStatus.Waiting or ClinicQueueStatus.Called)
                entry.Start(now, request.EncounterId);
            else if (entry.Status == ClinicQueueStatus.InConsultation)
                entry.LinkEncounter(request.EncounterId);

            unitOfWork.Repository<ClinicQueueEntry>().Update(entry);
        }

        await VisitCharges.LinkAppointmentAsync(dbContext, unitOfWork, request.EncounterId, appointment.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
