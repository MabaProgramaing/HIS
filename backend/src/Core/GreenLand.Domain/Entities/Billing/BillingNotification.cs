using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Where a Billing notification is delivered (spec §101).</summary>
public enum BillingNotificationChannel
{
    InApp = 1,
    Email = 2,
    Sms = 3,
    WhatsApp = 4,
    Push = 5,
}

public enum BillingNotificationStatus
{
    /// <summary>Handed over: shown in the inbox, or given to the mail / SMS / WhatsApp / push service.</summary>
    Delivered = 1,

    /// <summary>The channel's service was tried and refused or failed.</summary>
    Failed = 2,

    /// <summary>The channel has no provider configured on this server, so nothing was sent.</summary>
    NotConfigured = 3,

    /// <summary>The recipient has no address for this channel (no email, no phone number).</summary>
    NoAddress = 4,
}

/// <summary>
/// One notification to one person on one channel (spec §100-101). For the in-app channel it is the inbox item itself;
/// for the others it is the record of what was sent and what happened, so a channel that could not deliver leaves an
/// explanation rather than a silent gap. Written once and never edited apart from being read.
/// </summary>
public sealed class BillingNotification : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public BillingNotificationChannel Channel { get; private set; }

    /// <summary>The alert this is about, e.g. <c>InvoiceOverdue</c>.</summary>
    public string AlertType { get; private set; } = null!;

    public string Severity { get; private set; } = null!;

    public string Title { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    /// <summary>Alert type and day: a person is told about the same alert at most once a day on a channel.</summary>
    public string DedupeKey { get; private set; } = null!;

    public BillingNotificationStatus Status { get; private set; }

    /// <summary>Why a notification was not delivered, in words a person can act on.</summary>
    public string? StatusDetail { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    private BillingNotification()
    {
    }

    public static BillingNotification Create(
        Guid appUserId, BillingNotificationChannel channel, string alertType, string severity, string title, string body,
        string dedupeKey, DateTimeOffset occurredAt)
    {
        if (appUserId == Guid.Empty)
            throw new ArgumentException("A recipient is required.", nameof(appUserId));

        if (string.IsNullOrWhiteSpace(alertType) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body) || string.IsNullOrWhiteSpace(dedupeKey))
            throw new ArgumentException("An alert type, title, body and dedupe key are required.");

        return new BillingNotification
        {
            AppUserId = appUserId,
            Channel = channel,
            AlertType = alertType,
            Severity = severity,
            Title = title.Length > 200 ? title[..200] : title,
            Body = body.Length > 2000 ? body[..2000] : body,
            DedupeKey = dedupeKey,
            OccurredAt = occurredAt,
            Status = BillingNotificationStatus.Delivered,
        };
    }

    public void Record(BillingNotificationStatus status, string? detail)
    {
        Status = status;
        StatusDetail = status == BillingNotificationStatus.Delivered || string.IsNullOrWhiteSpace(detail)
            ? null
            : detail.Length > 500 ? detail[..500] : detail;
    }

    public void MarkRead(DateTimeOffset at) => ReadAt ??= at;
}
