using System.Globalization;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.Notifications;
using GreenLand.Domain.Entities.Emr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Appointments.Reminders;

/// <summary>Everything a reminder needs to know about one appointment, read once.</summary>
public sealed record ReminderTarget(
    Guid AppointmentId,
    Guid PatientId,
    AppointmentStatus Status,
    DateTimeOffset StartAt,
    DateTimeOffset LastChangedAt,
    string PatientName,
    string? PatientNameAr,
    string? Phone,
    string? Email,
    bool PrefersEnglish,
    string Doctor,
    string Department,
    string? DepartmentAr);

public static class ReminderTargets
{
    /// <summary>The appointments in <paramref name="appointments"/> with their patient, doctor and department.</summary>
    public static async Task<List<ReminderTarget>> LoadAsync(
        IApplicationDbContext dbContext, IQueryable<Appointment> appointments, CancellationToken cancellationToken)
    {
        var rows = await appointments
            .Join(dbContext.Patients.AsNoTracking(), a => a.PatientId, p => p.Id, (a, p) => new { a, p })
            .Join(dbContext.AppUsers.AsNoTracking(), x => x.a.ProviderId, u => u.Id, (x, u) => new
            {
                x.a.Id,
                x.a.PatientId,
                x.a.Status,
                x.a.StartAt,
                x.a.CreatedAt,
                x.a.UpdatedAt,
                x.a.DepartmentItemId,
                x.a.Department,
                PatientFirst = x.p.Name.FirstName,
                PatientLast = x.p.Name.LastName,
                x.p.ArabicName,
                x.p.PhoneNumber,
                x.p.Email,
                x.p.PreferredLanguageItemId,
                x.p.PreferredLanguage,
                DoctorFirst = u.Name.FirstName,
                DoctorLast = u.Name.LastName,
            })
            .ToListAsync(cancellationToken);

        var itemIds = rows.Select(r => r.DepartmentItemId)
            .Concat(rows.Where(r => r.PreferredLanguageItemId.HasValue).Select(r => r.PreferredLanguageItemId!.Value))
            .Distinct()
            .ToList();

        var items = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.NameAr })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        return
        [
            .. rows.Select(r =>
            {
                var languageCode = r.PreferredLanguageItemId is { } languageId && items.TryGetValue(languageId, out var language)
                    ? language.Code
                    : null;

                // Arabic unless the chart says English: this is a Palestinian hospital.
                var prefersEnglish = string.Equals(languageCode, "EN", StringComparison.OrdinalIgnoreCase)
                    || (languageCode is null && string.Equals(r.PreferredLanguage, "English", StringComparison.OrdinalIgnoreCase));

                return new ReminderTarget(
                    r.Id, r.PatientId, r.Status, r.StartAt, r.UpdatedAt ?? r.CreatedAt,
                    $"{r.PatientFirst} {r.PatientLast}".Trim(), r.ArabicName, r.PhoneNumber, r.Email, prefersEnglish,
                    $"{r.DoctorFirst} {r.DoctorLast}".Trim(), r.Department,
                    items.TryGetValue(r.DepartmentItemId, out var department) ? department.NameAr : null);
            }),
        ];
    }
}

/// <summary>Fills a reminder template for one appointment, in the patient's language and the clinic's time.</summary>
public static class ReminderComposer
{
    private static readonly string[] ArabicDays = ["الأحد", "الإثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"];

    public static string Compose(AppointmentReminderSettings settings, AppointmentReminderKind kind, ReminderTarget target)
    {
        var english = target.PrefersEnglish;
        var template = kind == AppointmentReminderKind.Confirmation
            ? english ? settings.ConfirmationTemplateEn : settings.ConfirmationTemplateAr
            : english ? settings.ReminderTemplateEn : settings.ReminderTemplateAr;

        var zone = TimeZoneInfo.FindSystemTimeZoneById(ClinicSchedule.DefaultTimeZoneId);
        var local = TimeZoneInfo.ConvertTime(target.StartAt, zone);
        var day = english ? local.DayOfWeek.ToString() : ArabicDays[(int)local.DayOfWeek];
        var date = $"{day} {local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";

        return new StringBuilder(template)
            .Replace("{patient}", english || string.IsNullOrWhiteSpace(target.PatientNameAr) ? target.PatientName : target.PatientNameAr)
            .Replace("{date}", date)
            .Replace("{time}", local.ToString("HH:mm", CultureInfo.InvariantCulture))
            .Replace("{doctor}", target.Doctor)
            .Replace("{department}", english || string.IsNullOrWhiteSpace(target.DepartmentAr) ? target.Department : target.DepartmentAr)
            .Replace("{hospital}", english ? settings.HospitalNameEn : settings.HospitalNameAr)
            .ToString();
    }

    public static string Subject(AppointmentReminderSettings settings, AppointmentReminderKind kind, bool english) =>
        (kind, english) switch
        {
            (AppointmentReminderKind.Confirmation, true) => $"Appointment confirmed - {settings.HospitalNameEn}",
            (AppointmentReminderKind.Confirmation, false) => $"تأكيد موعد - {settings.HospitalNameAr}",
            (_, true) => $"Appointment reminder - {settings.HospitalNameEn}",
            _ => $"تذكير بموعد - {settings.HospitalNameAr}",
        };
}

public static class PhoneNumbers
{
    /// <summary>Palestine's country code; numbers on file are mostly local (059..., 056...).</summary>
    public const string DefaultCountryCode = "970";

    /// <summary>
    /// International digits with no "+" (what SMS gateways and wa.me take): "+970 59 123 4567" and
    /// "0591234567" both become "970591234567". Null when there are too few digits to be a number.
    /// </summary>
    public static string? ToInternationalDigits(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        var digits = new string([.. phone.Where(char.IsAsciiDigit)]);

        if (digits.StartsWith("00", StringComparison.Ordinal))
            digits = digits[2..];
        else if (digits.StartsWith('0'))
            digits = DefaultCountryCode + digits[1..];

        return digits.Length is >= 9 and <= 15 ? digits : null;
    }
}

/// <summary>Sends one composed reminder on one channel and returns the log row -- never throws for a delivery failure.</summary>
public sealed class AppointmentReminderSender(IEmailService emailService, IEmailDeliveryStatus emailStatus, ISmsProvider smsProvider)
{
    public bool SmsConfigured => smsProvider.IsConfigured;

    public bool EmailConfigured => emailStatus.IsConfigured;

    public async Task<AppointmentReminder> SendAsync(
        ReminderTarget target,
        AppointmentReminderKind kind,
        AppointmentReminderChannel channel,
        string message,
        string subject,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var recipient = channel == AppointmentReminderChannel.Email
            ? target.Email
            : PhoneNumbers.ToInternationalDigits(target.Phone);

        AppointmentReminderStatus status;
        string? detail = null;

        if (channel == AppointmentReminderChannel.Sms && !smsProvider.IsConfigured
            || channel == AppointmentReminderChannel.Email && !emailStatus.IsConfigured
            || channel == AppointmentReminderChannel.WhatsApp)
        {
            status = AppointmentReminderStatus.NotConfigured;
            detail = $"No {channel} gateway is configured on this server.";
        }
        else if (string.IsNullOrWhiteSpace(recipient))
        {
            status = AppointmentReminderStatus.NoAddress;
            detail = channel == AppointmentReminderChannel.Email
                ? "The patient has no email address on file."
                : "The patient has no usable phone number on file.";
        }
        else
        {
            try
            {
                if (channel == AppointmentReminderChannel.Email)
                    await emailService.SendAsync(recipient, subject, HtmlBody(message, !target.PrefersEnglish), cancellationToken);
                else
                    await smsProvider.SendAsync(recipient, subject, message, cancellationToken);

                status = AppointmentReminderStatus.Sent;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                status = AppointmentReminderStatus.Failed;
                detail = $"The {channel} service failed ({exception.GetType().Name}).";
            }
        }

        return AppointmentReminder.Record(
            target.AppointmentId, target.PatientId, kind, channel, target.StartAt, recipient, message, status, detail, now);
    }

    private static string HtmlBody(string message, bool rightToLeft) =>
        $"<p dir=\"{(rightToLeft ? "rtl" : "ltr")}\" style=\"font-family:Tahoma,Arial,sans-serif;font-size:15px\">"
        + $"{System.Net.WebUtility.HtmlEncode(message)}</p>";
}

public static class ReminderSettingsStore
{
    /// <summary>The saved settings, or the defaults (reminders off) when nobody has saved any.</summary>
    public static async Task<AppointmentReminderSettings> LoadAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.AppointmentReminderSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken)
        ?? AppointmentReminderSettings.CreateDefault();
}
