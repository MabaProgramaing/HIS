using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Appointments.Reminders;

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record AppointmentReminderDto(
    Guid Id,
    string Kind,
    string Channel,
    string Status,
    string? Recipient,
    string Message,
    string? Detail,
    DateTimeOffset AttemptedAt);

public sealed record AppointmentReminderSettingsDto(
    bool IsEnabled,
    bool SmsEnabled,
    bool EmailEnabled,
    bool SendConfirmation,
    bool SendDayBefore,
    int DayBeforeHours,
    bool SendSameDay,
    int SameDayHours,
    TimeOnly QuietFrom,
    TimeOnly QuietUntil,
    string HospitalNameAr,
    string HospitalNameEn,
    string ConfirmationTemplateAr,
    string ConfirmationTemplateEn,
    string ReminderTemplateAr,
    string ReminderTemplateEn,
    bool SmsConfigured,
    bool EmailConfigured,
    IReadOnlyList<string> Placeholders);

/// <summary>A WhatsApp click-to-chat message ready for the front desk to send from its own WhatsApp.</summary>
public sealed record WhatsAppReminderDto(string Phone, string Message, string Url);

// --- requests -------------------------------------------------------------------------------------

/// <summary>The reminder sweep: sends whatever confirmations and reminders have fallen due. Hosted service only.</summary>
public sealed record SendDueAppointmentRemindersCommand : ICommand<Result<int>>, ISystemDispatchedRequest;

/// <summary>Sends a reminder now, by hand, on every channel the server can deliver (SMS, email).</summary>
public sealed record SendAppointmentReminderCommand(Guid AppointmentId)
    : ICommand<Result<IReadOnlyList<AppointmentReminderDto>>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

/// <summary>The text and wa.me link for a WhatsApp reminder; nothing is recorded until it is confirmed sent.</summary>
public sealed record PrepareWhatsAppReminderQuery(Guid AppointmentId) : IQuery<Result<WhatsAppReminderDto>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

/// <summary>The front desk sent the WhatsApp reminder; logs it so the board shows the patient was told.</summary>
public sealed record RecordWhatsAppReminderCommand(Guid AppointmentId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Write;
}

public sealed record ListAppointmentRemindersQuery(Guid AppointmentId)
    : IQuery<Result<IReadOnlyList<AppointmentReminderDto>>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.Read;
}

public sealed record GetAppointmentReminderSettingsQuery : IQuery<Result<AppointmentReminderSettingsDto>>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.ManageReminders;
}

public sealed record UpdateAppointmentReminderSettingsCommand(
    bool IsEnabled,
    bool SmsEnabled,
    bool EmailEnabled,
    bool SendConfirmation,
    bool SendDayBefore,
    int DayBeforeHours,
    bool SendSameDay,
    int SameDayHours,
    TimeOnly QuietFrom,
    TimeOnly QuietUntil,
    string HospitalNameAr,
    string HospitalNameEn,
    string ConfirmationTemplateAr,
    string ConfirmationTemplateEn,
    string ReminderTemplateAr,
    string ReminderTemplateEn) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => AppointmentPermissions.ManageReminders;
}

public sealed class UpdateAppointmentReminderSettingsCommandValidator : AbstractValidator<UpdateAppointmentReminderSettingsCommand>
{
    public UpdateAppointmentReminderSettingsCommandValidator()
    {
        RuleFor(x => x.DayBeforeHours)
            .InclusiveBetween(AppointmentReminderSettings.MinDayBeforeHours, AppointmentReminderSettings.MaxDayBeforeHours);
        RuleFor(x => x.SameDayHours)
            .InclusiveBetween(AppointmentReminderSettings.MinSameDayHours, AppointmentReminderSettings.MaxSameDayHours);
        RuleFor(x => x.SameDayHours)
            .LessThan(x => x.DayBeforeHours)
            .When(x => x.SendDayBefore && x.SendSameDay)
            .WithMessage("The same-day reminder must come after the day-before one.");
        RuleFor(x => x.HospitalNameAr).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxHospitalNameLength);
        RuleFor(x => x.HospitalNameEn).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxHospitalNameLength);
        RuleFor(x => x.ConfirmationTemplateAr).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxTemplateLength);
        RuleFor(x => x.ConfirmationTemplateEn).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxTemplateLength);
        RuleFor(x => x.ReminderTemplateAr).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxTemplateLength);
        RuleFor(x => x.ReminderTemplateEn).NotEmpty().MaximumLength(AppointmentReminderSettings.MaxTemplateLength);
    }
}

// --- planning -------------------------------------------------------------------------------------

/// <summary>A message already attempted for an appointment, as the planner needs to see it.</summary>
public sealed record ReminderLogEntry(
    AppointmentReminderKind Kind,
    AppointmentReminderChannel Channel,
    DateTimeOffset AppointmentStartAt,
    AppointmentReminderStatus Status,
    DateTimeOffset AttemptedAt);

/// <summary>Which scheduled message, if any, an appointment is due right now -- the sweep's rules in one place.</summary>
public static class ReminderPlanner
{
    /// <summary>A booking made or moved this recently is confirmed; older ones are not confirmed late.</summary>
    public static readonly TimeSpan ConfirmationWindow = TimeSpan.FromHours(2);

    /// <summary>A reminder this close to the appointment is no longer useful and is dropped.</summary>
    public static readonly TimeSpan MinimumNotice = TimeSpan.FromMinutes(15);

    /// <summary>Failed attempts on one channel before the sweep gives up on that message.</summary>
    public const int MaxFailedAttempts = 3;

    public static AppointmentReminderKind? DueKind(
        AppointmentReminderSettings settings, ReminderTarget target, IReadOnlyCollection<ReminderLogEntry> log, DateTimeOffset now)
    {
        if (target.Status != AppointmentStatus.Booked || target.StartAt - now < MinimumNotice)
            return null;

        var forThisTime = log.Where(l => l.AppointmentStartAt == target.StartAt).ToList();

        if (settings.SendConfirmation
            && now - target.LastChangedAt <= ConfirmationWindow
            && Pending(forThisTime, AppointmentReminderKind.Confirmation))
            return AppointmentReminderKind.Confirmation;

        // Closest reminder first: one booked tonight for tomorrow morning gets the same-day reminder only.
        foreach (var kind in new[] { AppointmentReminderKind.SameDay, AppointmentReminderKind.DayBefore })
        {
            if (settings.LeadTime(kind) is not { } lead || now < target.StartAt - lead)
                continue;

            // Anything the patient already received about this time inside the window (a confirmation,
            // a manual reminder, this very reminder) makes this one redundant.
            var told = forThisTime.Any(l => l.Status == AppointmentReminderStatus.Sent && l.AttemptedAt >= target.StartAt - lead);

            return told || !Pending(forThisTime, kind) ? null : kind;
        }

        return null;
    }

    /// <summary>
    /// Not yet attempted, or attempted and only ever failed (a gateway hiccup) with retries left. A message
    /// that reached a dead end -- no address, no gateway -- is not retried every five minutes.
    /// </summary>
    private static bool Pending(IReadOnlyCollection<ReminderLogEntry> log, AppointmentReminderKind kind)
    {
        var attempts = log.Where(l => l.Kind == kind).ToList();

        return attempts.Count == 0
            || (attempts.All(a => a.Status == AppointmentReminderStatus.Failed) && attempts.Count < MaxFailedAttempts * 2);
    }

    /// <summary>Whether a message of this kind still needs (re)sending on this channel.</summary>
    public static bool ChannelOpen(
        IReadOnlyCollection<ReminderLogEntry> log, AppointmentReminderKind kind, AppointmentReminderChannel channel, DateTimeOffset startAt)
    {
        var attempts = log.Where(l => l.Kind == kind && l.Channel == channel && l.AppointmentStartAt == startAt).ToList();

        return attempts.Count == 0
            || (attempts.All(a => a.Status == AppointmentReminderStatus.Failed) && attempts.Count < MaxFailedAttempts);
    }
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class SendDueAppointmentRemindersCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, AppointmentReminderSender sender)
    : IRequestHandler<SendDueAppointmentRemindersCommand, Result<int>>
{
    /// <summary>Messages per pass; anything beyond goes out on the next pass, five minutes later.</summary>
    public const int MaxPerPass = 200;

    public async Task<Result<int>> Handle(SendDueAppointmentRemindersCommand request, CancellationToken cancellationToken)
    {
        var settings = await ReminderSettingsStore.LoadAsync(dbContext, cancellationToken);

        if (!settings.IsEnabled)
            return Result.Success(0);

        var channels = new List<AppointmentReminderChannel>();
        if (settings.SmsEnabled && sender.SmsConfigured)
            channels.Add(AppointmentReminderChannel.Sms);
        if (settings.EmailEnabled && sender.EmailConfigured)
            channels.Add(AppointmentReminderChannel.Email);

        // Without a working channel there is nothing to send and nothing worth logging every five minutes.
        if (channels.Count == 0)
            return Result.Success(0);

        var now = clock.UtcNow;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ClinicSchedule.DefaultTimeZoneId);

        if (settings.IsQuiet(TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime)))
            return Result.Success(0);

        var today = ClinicClock.LocalDate(now);
        var lastDay = today.AddDays(settings.DayBeforeHours / 24 + 2);

        // Narrowed by clinic day in SQL; instants are compared in memory (see AppointmentBooking).
        var targets = (await ReminderTargets.LoadAsync(
                dbContext,
                dbContext.Appointments.AsNoTracking()
                    .Where(a => a.Status == AppointmentStatus.Booked && a.ClinicDate >= today && a.ClinicDate <= lastDay),
                cancellationToken))
            .Where(t => t.StartAt > now)
            .ToList();

        if (targets.Count == 0)
            return Result.Success(0);

        var ids = targets.Select(t => t.AppointmentId).ToList();
        var log = (await dbContext.AppointmentReminders.AsNoTracking()
                .Where(r => ids.Contains(r.AppointmentId))
                .Select(r => new { r.AppointmentId, Entry = new ReminderLogEntry(r.Kind, r.Channel, r.AppointmentStartAt, r.Status, r.AttemptedAt) })
                .ToListAsync(cancellationToken))
            .GroupBy(r => r.AppointmentId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<ReminderLogEntry>)[.. g.Select(r => r.Entry)]);

        var repository = unitOfWork.Repository<AppointmentReminder>();
        var sent = 0;

        foreach (var target in targets.OrderBy(t => t.StartAt))
        {
            var entries = log.GetValueOrDefault(target.AppointmentId) ?? [];

            if (ReminderPlanner.DueKind(settings, target, entries, now) is not { } kind)
                continue;

            var message = ReminderComposer.Compose(settings, kind, target);
            var subject = ReminderComposer.Subject(settings, kind, target.PrefersEnglish);

            foreach (var channel in channels.Where(c => ReminderPlanner.ChannelOpen(entries, kind, c, target.StartAt)))
            {
                await repository.AddAsync(
                    await sender.SendAsync(target, kind, channel, message, subject, now, cancellationToken), cancellationToken);
                sent++;
            }

            if (sent >= MaxPerPass)
                break;
        }

        if (sent > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(sent);
    }
}

internal static class ReminderErrors
{
    public static Error NotFound(Guid id) => Error.NotFound("Appointment.NotFound", $"Appointment '{id}' was not found.");

    public static readonly Error NotUpcoming = Error.Conflict(
        "AppointmentReminder.NotUpcoming", "Only an upcoming booked appointment can be reminded.");

    public static readonly Error NoChannel = Error.Validation(
        "AppointmentReminder.NoChannel", "No SMS or email gateway is configured on this server. Send the reminder by WhatsApp instead.");

    public static readonly Error NoPhone = Error.Validation(
        "AppointmentReminder.NoPhone", "The patient has no usable phone number on file.");

    public static async Task<Result<ReminderTarget>> LoadUpcomingAsync(
        IApplicationDbContext dbContext, Guid appointmentId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var target = (await ReminderTargets.LoadAsync(
            dbContext, dbContext.Appointments.AsNoTracking().Where(a => a.Id == appointmentId), cancellationToken)).FirstOrDefault();

        if (target is null)
            return Result.Failure<ReminderTarget>(NotFound(appointmentId));

        return target.Status == AppointmentStatus.Booked && target.StartAt > now
            ? Result.Success(target)
            : Result.Failure<ReminderTarget>(NotUpcoming);
    }

    public static AppointmentReminderDto ToDto(AppointmentReminder r) => new(
        r.Id, r.Kind.ToString(), r.Channel.ToString(), r.Status.ToString(), r.Recipient, r.Message, r.Detail, r.AttemptedAt);
}

public sealed class SendAppointmentReminderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, AppointmentReminderSender sender)
    : IRequestHandler<SendAppointmentReminderCommand, Result<IReadOnlyList<AppointmentReminderDto>>>
{
    public async Task<Result<IReadOnlyList<AppointmentReminderDto>>> Handle(
        SendAppointmentReminderCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var target = await ReminderErrors.LoadUpcomingAsync(dbContext, request.AppointmentId, now, cancellationToken);

        if (target.IsFailure)
            return Result.Failure<IReadOnlyList<AppointmentReminderDto>>(target.FirstError);

        // A hand-sent reminder uses whatever can deliver, whether or not the automatic sweep is switched on.
        var channels = new List<AppointmentReminderChannel>();
        if (sender.SmsConfigured)
            channels.Add(AppointmentReminderChannel.Sms);
        if (sender.EmailConfigured)
            channels.Add(AppointmentReminderChannel.Email);

        if (channels.Count == 0)
            return Result.Failure<IReadOnlyList<AppointmentReminderDto>>(ReminderErrors.NoChannel);

        var settings = await ReminderSettingsStore.LoadAsync(dbContext, cancellationToken);
        var message = ReminderComposer.Compose(settings, AppointmentReminderKind.Manual, target.Value);
        var subject = ReminderComposer.Subject(settings, AppointmentReminderKind.Manual, target.Value.PrefersEnglish);
        var repository = unitOfWork.Repository<AppointmentReminder>();
        var results = new List<AppointmentReminder>();

        foreach (var channel in channels)
        {
            var reminder = await sender.SendAsync(
                target.Value, AppointmentReminderKind.Manual, channel, message, subject, now, cancellationToken);
            await repository.AddAsync(reminder, cancellationToken);
            results.Add(reminder);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AppointmentReminderDto>>([.. results.Select(ReminderErrors.ToDto)]);
    }
}

public sealed class PrepareWhatsAppReminderQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<PrepareWhatsAppReminderQuery, Result<WhatsAppReminderDto>>
{
    public async Task<Result<WhatsAppReminderDto>> Handle(PrepareWhatsAppReminderQuery request, CancellationToken cancellationToken)
    {
        var target = await ReminderErrors.LoadUpcomingAsync(dbContext, request.AppointmentId, clock.UtcNow, cancellationToken);

        if (target.IsFailure)
            return Result.Failure<WhatsAppReminderDto>(target.FirstError);

        if (PhoneNumbers.ToInternationalDigits(target.Value.Phone) is not { } phone)
            return Result.Failure<WhatsAppReminderDto>(ReminderErrors.NoPhone);

        var settings = await ReminderSettingsStore.LoadAsync(dbContext, cancellationToken);
        var message = ReminderComposer.Compose(settings, AppointmentReminderKind.Manual, target.Value);

        return Result.Success(new WhatsAppReminderDto(phone, message, $"https://wa.me/{phone}?text={Uri.EscapeDataString(message)}"));
    }
}

public sealed class RecordWhatsAppReminderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<RecordWhatsAppReminderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordWhatsAppReminderCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var target = await ReminderErrors.LoadUpcomingAsync(dbContext, request.AppointmentId, now, cancellationToken);

        if (target.IsFailure)
            return Result.Failure<Guid>(target.FirstError);

        if (PhoneNumbers.ToInternationalDigits(target.Value.Phone) is not { } phone)
            return Result.Failure<Guid>(ReminderErrors.NoPhone);

        var settings = await ReminderSettingsStore.LoadAsync(dbContext, cancellationToken);
        var reminder = AppointmentReminder.Record(
            target.Value.AppointmentId, target.Value.PatientId, AppointmentReminderKind.Manual, AppointmentReminderChannel.WhatsApp,
            target.Value.StartAt, phone, ReminderComposer.Compose(settings, AppointmentReminderKind.Manual, target.Value),
            AppointmentReminderStatus.Sent, null, now);

        await unitOfWork.Repository<AppointmentReminder>().AddAsync(reminder, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reminder.Id);
    }
}

public sealed class ListAppointmentRemindersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAppointmentRemindersQuery, Result<IReadOnlyList<AppointmentReminderDto>>>
{
    public async Task<Result<IReadOnlyList<AppointmentReminderDto>>> Handle(
        ListAppointmentRemindersQuery request, CancellationToken cancellationToken)
    {
        var reminders = await dbContext.AppointmentReminders.AsNoTracking()
            .Where(r => r.AppointmentId == request.AppointmentId)
            .ToListAsync(cancellationToken);

        // Newest first, ordered in memory (DateTimeOffset ORDER BY does not translate everywhere).
        return Result.Success<IReadOnlyList<AppointmentReminderDto>>(
            [.. reminders.OrderByDescending(r => r.AttemptedAt).Select(ReminderErrors.ToDto)]);
    }
}

public sealed class GetAppointmentReminderSettingsQueryHandler(IApplicationDbContext dbContext, AppointmentReminderSender sender)
    : IRequestHandler<GetAppointmentReminderSettingsQuery, Result<AppointmentReminderSettingsDto>>
{
    public async Task<Result<AppointmentReminderSettingsDto>> Handle(
        GetAppointmentReminderSettingsQuery request, CancellationToken cancellationToken)
    {
        var s = await ReminderSettingsStore.LoadAsync(dbContext, cancellationToken);

        return Result.Success(new AppointmentReminderSettingsDto(
            s.IsEnabled, s.SmsEnabled, s.EmailEnabled, s.SendConfirmation, s.SendDayBefore, s.DayBeforeHours,
            s.SendSameDay, s.SameDayHours, s.QuietFrom, s.QuietUntil, s.HospitalNameAr, s.HospitalNameEn,
            s.ConfirmationTemplateAr, s.ConfirmationTemplateEn, s.ReminderTemplateAr, s.ReminderTemplateEn,
            sender.SmsConfigured, sender.EmailConfigured, AppointmentReminderSettings.Placeholders));
    }
}

public sealed class UpdateAppointmentReminderSettingsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateAppointmentReminderSettingsCommand, Result>
{
    public async Task<Result> Handle(UpdateAppointmentReminderSettingsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AppointmentReminderSettings>();
        var existing = await dbContext.AppointmentReminderSettings.FirstOrDefaultAsync(cancellationToken);
        var settings = existing ?? AppointmentReminderSettings.CreateDefault();

        settings.Update(
            request.IsEnabled, request.SmsEnabled, request.EmailEnabled, request.SendConfirmation,
            request.SendDayBefore, request.DayBeforeHours, request.SendSameDay, request.SameDayHours,
            request.QuietFrom, request.QuietUntil, request.HospitalNameAr, request.HospitalNameEn,
            request.ConfirmationTemplateAr, request.ConfirmationTemplateEn, request.ReminderTemplateAr, request.ReminderTemplateEn);

        if (existing is null)
            await repository.AddAsync(settings, cancellationToken);
        else
            repository.Update(settings);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
