using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// How the hospital reminds patients of their appointments: on or off, which channels, which reminders
/// and how long before, the hours it keeps quiet, and the wording in Arabic and English. One row for the
/// hospital; until someone saves it, <see cref="CreateDefault"/> is what applies -- and that is
/// <b>off</b>, so turning reminders on is a decision someone makes, never a side effect of a deploy.
///
/// <para>
/// Templates are narrative text (structured-data policy: free text is for narrative) with placeholders
/// <c>{patient}</c>, <c>{date}</c>, <c>{time}</c>, <c>{doctor}</c>, <c>{department}</c> and
/// <c>{hospital}</c> filled in per appointment.
/// </para>
/// </summary>
public sealed class AppointmentReminderSettings : AuditableEntity
{
    public const int MaxTemplateLength = 600;
    public const int MaxHospitalNameLength = 150;
    public const int MinDayBeforeHours = 2;
    public const int MaxDayBeforeHours = 72;
    public const int MinSameDayHours = 1;
    public const int MaxSameDayHours = 12;

    public static readonly IReadOnlyList<string> Placeholders = ["{patient}", "{date}", "{time}", "{doctor}", "{department}", "{hospital}"];

    public bool IsEnabled { get; private set; }

    public bool SmsEnabled { get; private set; }

    public bool EmailEnabled { get; private set; }

    public bool SendConfirmation { get; private set; }

    public bool SendDayBefore { get; private set; }

    public int DayBeforeHours { get; private set; }

    public bool SendSameDay { get; private set; }

    public int SameDayHours { get; private set; }

    /// <summary>Clinic-local start of the quiet hours: nothing is sent from here until <see cref="QuietUntil"/>.</summary>
    public TimeOnly QuietFrom { get; private set; }

    public TimeOnly QuietUntil { get; private set; }

    public string HospitalNameAr { get; private set; } = null!;

    public string HospitalNameEn { get; private set; } = null!;

    public string ConfirmationTemplateAr { get; private set; } = null!;

    public string ConfirmationTemplateEn { get; private set; } = null!;

    public string ReminderTemplateAr { get; private set; } = null!;

    public string ReminderTemplateEn { get; private set; } = null!;

    private AppointmentReminderSettings()
    {
    }

    public static AppointmentReminderSettings CreateDefault() => new()
    {
        IsEnabled = false,
        SmsEnabled = true,
        EmailEnabled = true,
        SendConfirmation = true,
        SendDayBefore = true,
        DayBeforeHours = 24,
        SendSameDay = true,
        SameDayHours = 3,
        QuietFrom = new TimeOnly(21, 0),
        QuietUntil = new TimeOnly(8, 0),
        HospitalNameAr = "مستشفى الرحمة",
        HospitalNameEn = "Al-Rahma Hospital",
        ConfirmationTemplateAr =
            "مرحباً {patient}، تم تأكيد موعدك في {hospital} - {department} مع {doctor} يوم {date} الساعة {time}.",
        ConfirmationTemplateEn =
            "Hello {patient}, your appointment at {hospital} - {department} with {doctor} is confirmed for {date} at {time}.",
        ReminderTemplateAr =
            "تذكير: {patient}، لديك موعد في {hospital} - {department} مع {doctor} يوم {date} الساعة {time}. يرجى الحضور قبل الموعد بـ 15 دقيقة.",
        ReminderTemplateEn =
            "Reminder: {patient}, you have an appointment at {hospital} - {department} with {doctor} on {date} at {time}. Please arrive 15 minutes early.",
    };

    public void Update(
        bool isEnabled,
        bool smsEnabled,
        bool emailEnabled,
        bool sendConfirmation,
        bool sendDayBefore,
        int dayBeforeHours,
        bool sendSameDay,
        int sameDayHours,
        TimeOnly quietFrom,
        TimeOnly quietUntil,
        string hospitalNameAr,
        string hospitalNameEn,
        string confirmationTemplateAr,
        string confirmationTemplateEn,
        string reminderTemplateAr,
        string reminderTemplateEn)
    {
        if (dayBeforeHours is < MinDayBeforeHours or > MaxDayBeforeHours)
            throw new ArgumentOutOfRangeException(nameof(dayBeforeHours));

        if (sameDayHours is < MinSameDayHours or > MaxSameDayHours)
            throw new ArgumentOutOfRangeException(nameof(sameDayHours));

        if (sendDayBefore && sendSameDay && sameDayHours >= dayBeforeHours)
            throw new ArgumentException("The same-day reminder must come after the day-before one.", nameof(sameDayHours));

        IsEnabled = isEnabled;
        SmsEnabled = smsEnabled;
        EmailEnabled = emailEnabled;
        SendConfirmation = sendConfirmation;
        SendDayBefore = sendDayBefore;
        DayBeforeHours = dayBeforeHours;
        SendSameDay = sendSameDay;
        SameDayHours = sameDayHours;
        QuietFrom = quietFrom;
        QuietUntil = quietUntil;
        HospitalNameAr = Required(hospitalNameAr, MaxHospitalNameLength, nameof(hospitalNameAr));
        HospitalNameEn = Required(hospitalNameEn, MaxHospitalNameLength, nameof(hospitalNameEn));
        ConfirmationTemplateAr = Required(confirmationTemplateAr, MaxTemplateLength, nameof(confirmationTemplateAr));
        ConfirmationTemplateEn = Required(confirmationTemplateEn, MaxTemplateLength, nameof(confirmationTemplateEn));
        ReminderTemplateAr = Required(reminderTemplateAr, MaxTemplateLength, nameof(reminderTemplateAr));
        ReminderTemplateEn = Required(reminderTemplateEn, MaxTemplateLength, nameof(reminderTemplateEn));
    }

    /// <summary>Whether a clinic-local time falls in the quiet hours (which may run past midnight).</summary>
    public bool IsQuiet(TimeOnly localTime)
    {
        if (QuietFrom == QuietUntil)
            return false;

        return QuietFrom < QuietUntil
            ? localTime >= QuietFrom && localTime < QuietUntil
            : localTime >= QuietFrom || localTime < QuietUntil;
    }

    /// <summary>How long before the appointment a scheduled reminder of this kind falls due.</summary>
    public TimeSpan? LeadTime(AppointmentReminderKind kind) => kind switch
    {
        AppointmentReminderKind.DayBefore when SendDayBefore => TimeSpan.FromHours(DayBeforeHours),
        AppointmentReminderKind.SameDay when SendSameDay => TimeSpan.FromHours(SameDayHours),
        _ => null,
    };

    private static string Required(string value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", name);

        var trimmed = value.Trim();

        if (trimmed.Length > max)
            throw new ArgumentException($"At most {max} characters.", name);

        return trimmed;
    }
}
