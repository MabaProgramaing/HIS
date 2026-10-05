using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.Appointments.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Appointments.Queries;

public sealed record ListClinicSchedulesQuery(Guid? ProviderId = null, Guid? DepartmentItemId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<ClinicScheduleDto>>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Read;
}

/// <summary>A provider's slots on one clinic-local date, each marked free, taken or already past.</summary>
public sealed record GetAvailableSlotsQuery(Guid ProviderId, DateOnly Date, Guid? DepartmentItemId = null)
    : IQuery<Result<IReadOnlyList<AppointmentSlotDto>>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Read;
}

/// <summary>Appointments on clinic-local dates <paramref name="From"/>..<paramref name="To"/> -- the day board.</summary>
public sealed record ListAppointmentsQuery(
    DateOnly From,
    DateOnly To,
    Guid? ProviderId = null,
    Guid? DepartmentItemId = null,
    AppointmentStatus? Status = null) : IQuery<Result<IReadOnlyList<AppointmentDto>>>, IRequirePermission
{
    /// <summary>A board shows a day or a week; a month is the widest a list of individual bookings stays readable.</summary>
    public const int MaxRangeDays = 31;

    public string PermissionCode => AppointmentPermissions.Read;
}

public sealed record ListAppointmentsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<AppointmentDto>>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Read;
}

public sealed record GetAppointmentQuery(Guid Id) : IQuery<Result<AppointmentDto>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Read;
}

public sealed class GetAvailableSlotsQueryValidator : AbstractValidator<GetAvailableSlotsQuery>
{
    public GetAvailableSlotsQueryValidator()
    {
        RuleFor(x => x.ProviderId).NotEmpty();
        RuleFor(x => x.DepartmentItemId).NotEqual(Guid.Empty).When(x => x.DepartmentItemId.HasValue);
    }
}

public sealed class ListAppointmentsQueryValidator : AbstractValidator<ListAppointmentsQuery>
{
    public ListAppointmentsQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("The end of the range must not be before its start.");
        RuleFor(x => x).Must(x => x.To.DayNumber - x.From.DayNumber <= ListAppointmentsQuery.MaxRangeDays)
            .WithName("Range")
            .WithMessage($"The range may span at most {ListAppointmentsQuery.MaxRangeDays} days.");
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
    }
}

public sealed class ListClinicSchedulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicSchedulesQuery, Result<IReadOnlyList<ClinicScheduleDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicScheduleDto>>> Handle(ListClinicSchedulesQuery request, CancellationToken cancellationToken)
    {
        var schedules = dbContext.ClinicSchedules.AsNoTracking();

        if (!request.IncludeInactive)
            schedules = schedules.Where(s => s.IsActive);

        if (request.ProviderId is { } providerId)
            schedules = schedules.Where(s => s.ProviderId == providerId);

        if (request.DepartmentItemId is { } departmentItemId)
            schedules = schedules.Where(s => s.DepartmentItemId == departmentItemId);

        var rows = await schedules
            .Join(dbContext.AppUsers.AsNoTracking(), s => s.ProviderId, u => u.Id, (s, u) => new { Schedule = s, u.Name })
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicScheduleDto>>(
        [
            .. rows
                .OrderBy(r => r.Name.LastName).ThenBy(r => r.Name.FirstName)
                .ThenBy(r => WeekOrder(r.Schedule.DayOfWeek)).ThenBy(r => r.Schedule.StartTime)
                .Select(r => new ClinicScheduleDto(
                    r.Schedule.Id, r.Schedule.ProviderId, $"{r.Name.FirstName} {r.Name.LastName}",
                    r.Schedule.DepartmentItemId, r.Schedule.Department, r.Schedule.DayOfWeek.ToString(),
                    r.Schedule.StartTime, r.Schedule.EndTime, r.Schedule.SlotMinutes, r.Schedule.TimeZoneId,
                    r.Schedule.EffectiveFrom, r.Schedule.EffectiveTo, r.Schedule.IsActive)),
        ]);
    }

    /// <summary>The clinic week starts on Saturday here (Palestinian working week), so Friday sorts last.</summary>
    private static int WeekOrder(DayOfWeek day) => ((int)day + 1) % 7;
}

public sealed class GetAvailableSlotsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetAvailableSlotsQuery, Result<IReadOnlyList<AppointmentSlotDto>>>
{
    public async Task<Result<IReadOnlyList<AppointmentSlotDto>>> Handle(GetAvailableSlotsQuery request, CancellationToken cancellationToken)
    {
        var schedules = await dbContext.ClinicSchedules.AsNoTracking()
            .Where(s => s.ProviderId == request.ProviderId && s.IsActive
                && (request.DepartmentItemId == null || s.DepartmentItemId == request.DepartmentItemId))
            .ToListAsync(cancellationToken);

        var running = schedules.Where(s => s.RunsOn(request.Date)).ToList();

        if (running.Count == 0)
            return Result.Success<IReadOnlyList<AppointmentSlotDto>>([]);

        var held = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.ProviderId == request.ProviderId
                && AppointmentBooking.HoldingStatuses.Contains(a.Status)
                && a.ClinicDate >= request.Date.AddDays(-1)
                && a.ClinicDate <= request.Date.AddDays(1))
            .Select(a => new { a.StartAt, a.EndAt })
            .ToListAsync(cancellationToken);

        var now = clock.UtcNow;

        var slots = running
            .SelectMany(schedule => schedule.SlotsOn(request.Date).Select(slot =>
            {
                var taken = held.Any(a => a.StartAt < slot.End && a.EndAt > slot.Start);
                var past = slot.Start < now;
                return new AppointmentSlotDto(
                    slot.Start, slot.End, schedule.Id, schedule.DepartmentItemId, schedule.Department, !taken && !past, past);
            }))
            .OrderBy(s => s.StartAt)
            .ToList();

        return Result.Success<IReadOnlyList<AppointmentSlotDto>>(slots);
    }
}

public sealed class ListAppointmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAppointmentsQuery, Result<IReadOnlyList<AppointmentDto>>>
{
    public async Task<Result<IReadOnlyList<AppointmentDto>>> Handle(ListAppointmentsQuery request, CancellationToken cancellationToken)
    {
        var appointments = dbContext.Appointments.AsNoTracking()
            .Where(a => a.ClinicDate >= request.From && a.ClinicDate <= request.To);

        if (request.ProviderId is { } providerId)
            appointments = appointments.Where(a => a.ProviderId == providerId);

        if (request.DepartmentItemId is { } departmentItemId)
            appointments = appointments.Where(a => a.DepartmentItemId == departmentItemId);

        if (request.Status is { } status)
            appointments = appointments.Where(a => a.Status == status);

        return Result.Success(await AppointmentProjection.ToDtosAsync(dbContext, appointments, cancellationToken));
    }
}

public sealed class ListAppointmentsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAppointmentsForPatientQuery, Result<IReadOnlyList<AppointmentDto>>>
{
    public async Task<Result<IReadOnlyList<AppointmentDto>>> Handle(ListAppointmentsForPatientQuery request, CancellationToken cancellationToken)
    {
        var appointments = dbContext.Appointments.AsNoTracking().Where(a => a.PatientId == request.PatientId);
        var items = await AppointmentProjection.ToDtosAsync(dbContext, appointments, cancellationToken);

        // Most recent first on a patient's own list; the day board reads earliest first.
        return Result.Success<IReadOnlyList<AppointmentDto>>([.. items.OrderByDescending(i => i.StartAt)]);
    }
}

public sealed class GetAppointmentQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAppointmentQuery, Result<AppointmentDto>>
{
    public async Task<Result<AppointmentDto>> Handle(GetAppointmentQuery request, CancellationToken cancellationToken)
    {
        var items = await AppointmentProjection.ToDtosAsync(
            dbContext, dbContext.Appointments.AsNoTracking().Where(a => a.Id == request.Id), cancellationToken);

        return items.Count == 0
            ? Result.Failure<AppointmentDto>(Error.NotFound("Appointment.NotFound", $"Appointment '{request.Id}' was not found."))
            : Result.Success(items[0]);
    }
}

internal static class AppointmentProjection
{
    public static async Task<IReadOnlyList<AppointmentDto>> ToDtosAsync(
        IApplicationDbContext dbContext, IQueryable<Appointment> appointments, CancellationToken cancellationToken)
    {
        var rows = await appointments
            .Join(dbContext.Patients.AsNoTracking(), a => a.PatientId, p => p.Id, (a, p) => new { Appointment = a, Patient = p })
            .Join(dbContext.AppUsers.AsNoTracking(), x => x.Appointment.ProviderId, u => u.Id, (x, u) => new
            {
                x.Appointment,
                PatientFirst = x.Patient.Name.FirstName,
                PatientLast = x.Patient.Name.LastName,
                x.Patient.Mrn,
                x.Patient.PhoneNumber,
                ProviderFirst = u.Name.FirstName,
                ProviderLast = u.Name.LastName,
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Appointment.Id).ToList();
        var reminders = ids.Count == 0
            ? []
            : await dbContext.AppointmentReminders.AsNoTracking()
                .Where(r => ids.Contains(r.AppointmentId))
                .Select(r => new { r.AppointmentId, r.Kind, r.Channel, r.Status, r.AttemptedAt, r.Detail })
                .ToListAsync(cancellationToken);

        // The latest attempt per appointment, picked in memory for the same reason as the ordering below.
        var lastReminder = reminders
            .GroupBy(r => r.AppointmentId)
            .ToDictionary(g => g.Key, g =>
            {
                var latest = g.OrderByDescending(r => r.AttemptedAt).First();
                return new AppointmentReminderSummaryDto(
                    latest.Kind.ToString(), latest.Channel.ToString(), latest.Status.ToString(), latest.AttemptedAt, latest.Detail);
            });

        var billing = await BillingStatusesAsync(dbContext, ids, cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY does not translate on every provider.
        return
        [
            .. rows.OrderBy(r => r.Appointment.StartAt).Select(r => new AppointmentDto(
                r.Appointment.Id, r.Appointment.PatientId, $"{r.PatientFirst} {r.PatientLast}", r.Mrn, r.PhoneNumber,
                r.Appointment.ProviderId, $"{r.ProviderFirst} {r.ProviderLast}",
                r.Appointment.DepartmentItemId, r.Appointment.Department,
                r.Appointment.StartAt, r.Appointment.EndAt, r.Appointment.ClinicDate,
                r.Appointment.ReasonItemId, r.Appointment.Reason, r.Appointment.Notes,
                r.Appointment.Status.ToString(), r.Appointment.QueueNumber, r.Appointment.CheckedInAt,
                r.Appointment.EncounterId, r.Appointment.CancellationReason,
                lastReminder.GetValueOrDefault(r.Appointment.Id),
                billing.GetValueOrDefault(r.Appointment.Id))),
        ];
    }

    /// <summary>
    /// Where each appointment's charges stand: <c>Unbilled</c> while any is pending, <c>Due</c> once all are
    /// invoiced but something is unpaid, <c>Paid</c> when every invoice is settled. No charges, no status.
    /// </summary>
    private static async Task<Dictionary<Guid, string>> BillingStatusesAsync(
        IApplicationDbContext dbContext, List<Guid> appointmentIds, CancellationToken cancellationToken)
    {
        if (appointmentIds.Count == 0)
            return [];

        var charges = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.AppointmentId != null && appointmentIds.Contains(c.AppointmentId.Value)
                && c.Status != Domain.Entities.Billing.PatientChargeStatus.Voided)
            .GroupJoin(dbContext.SalesInvoices.AsNoTracking(), c => c.SalesInvoiceId, i => i.Id, (c, i) => new { c, i })
            .SelectMany(x => x.i.DefaultIfEmpty(), (x, i) => new
            {
                AppointmentId = x.c.AppointmentId!.Value,
                x.c.Status,
                Amount = i == null ? 0m : i.Amount,
                Paid = i == null ? 0m : i.AmountPaid + i.AmountCredited,
            })
            .ToListAsync(cancellationToken);

        return charges
            .GroupBy(c => c.AppointmentId)
            .ToDictionary(g => g.Key, g =>
                g.Any(c => c.Status == Domain.Entities.Billing.PatientChargeStatus.Pending) ? "Unbilled"
                : g.Any(c => c.Paid < c.Amount) ? "Due"
                : "Paid");
    }
}
