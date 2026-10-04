using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Why a patient was messaged about an appointment.</summary>
public enum AppointmentReminderKind
{
    /// <summary>Sent once, shortly after the booking (or a move) is made.</summary>
    Confirmation,

    /// <summary>The day before: lead time set in <see cref="AppointmentReminderSettings.DayBeforeHours"/>.</summary>
    DayBefore,

    /// <summary>A few hours before: lead time set in <see cref="AppointmentReminderSettings.SameDayHours"/>.</summary>
    SameDay,

    /// <summary>Sent by hand from the front desk.</summary>
    Manual,
}

public enum AppointmentReminderChannel
{
    Sms,
    Email,

    /// <summary>
    /// Sent by a person through WhatsApp click-to-chat: the system prepares the text and the link, the
    /// front desk presses send on its own WhatsApp. Recorded so the board shows the patient was told.
    /// </summary>
    WhatsApp,
}

public enum AppointmentReminderStatus
{
    Sent,
    Failed,

    /// <summary>No gateway is configured for the channel on this server; nothing left the building.</summary>
    NotConfigured,

    /// <summary>The patient has no phone number / email address on file for the channel.</summary>
    NoAddress,
}

/// <summary>
/// One message to a patient about one appointment, on one channel: the delivery log the board reads,
/// and the ledger that keeps the reminder sweep from sending the same reminder twice.
///
/// <para>
/// <see cref="AppointmentStartAt"/> pins the reminder to the time it announced. Moving an appointment
/// gives it a new start, so the new time is confirmed and reminded afresh, and the old rows stay as a
/// record of what the patient was told before.
/// </para>
/// </summary>
public sealed class AppointmentReminder : AuditableEntity
{
    public const int MaxMessageLength = 1000;
    public const int MaxDetailLength = 300;

    public Guid AppointmentId { get; private set; }

    public Guid PatientId { get; private set; }

    public AppointmentReminderKind Kind { get; private set; }

    public AppointmentReminderChannel Channel { get; private set; }

    public DateTimeOffset AppointmentStartAt { get; private set; }

    /// <summary>Phone number or email address the message went to (a snapshot; the chart may change).</summary>
    public string? Recipient { get; private set; }

    public string Message { get; private set; } = null!;

    public AppointmentReminderStatus Status { get; private set; }

    /// <summary>Why it was not delivered, in words for whoever reads the board.</summary>
    public string? Detail { get; private set; }

    public DateTimeOffset AttemptedAt { get; private set; }

    private AppointmentReminder()
    {
    }

    public static AppointmentReminder Record(
        Guid appointmentId,
        Guid patientId,
        AppointmentReminderKind kind,
        AppointmentReminderChannel channel,
        DateTimeOffset appointmentStartAt,
        string? recipient,
        string message,
        AppointmentReminderStatus status,
        string? detail,
        DateTimeOffset attemptedAt)
    {
        if (appointmentId == Guid.Empty)
            throw new ArgumentException("The appointment is required.", nameof(appointmentId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("The patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("The message is required.", nameof(message));

        var text = message.Trim();

        return new AppointmentReminder
        {
            AppointmentId = appointmentId,
            PatientId = patientId,
            Kind = kind,
            Channel = channel,
            AppointmentStartAt = appointmentStartAt,
            Recipient = string.IsNullOrWhiteSpace(recipient) ? null : recipient.Trim(),
            Message = text.Length > MaxMessageLength ? text[..MaxMessageLength] : text,
            Status = status,
            Detail = string.IsNullOrWhiteSpace(detail) ? null : Truncate(detail.Trim(), MaxDetailLength),
            AttemptedAt = attemptedAt,
        };
    }

    private static string Truncate(string value, int length) => value.Length > length ? value[..length] : value;
}
