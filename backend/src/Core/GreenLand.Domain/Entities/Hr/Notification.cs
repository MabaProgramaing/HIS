using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One delivery attempt of a notification (spec §102) -- one row per (recipient, channel) pair, so an
/// in-app copy and an email copy of the same event are two independent rows with independent delivery
/// status, never one row trying to represent both. <see cref="ReferenceEntityType"/> and
/// <see cref="ReferenceEntityId"/> exist purely as a dedup key for the recurring scan jobs
/// (e.g. <c>CredentialExpiryNotificationJob</c>) to check "have I already notified this employee about this
/// exact record recently" -- they carry no FK constraint since the referenced entity type varies by
/// <see cref="NotificationType"/>.
/// </summary>
public sealed class Notification : AuditableEntity
{
    public Guid RecipientEmployeeId { get; private set; }

    public NotificationType Type { get; private set; }

    public NotificationChannel Channel { get; private set; }

    public string Subject { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    public NotificationDeliveryStatus Status { get; private set; }

    /// <summary>Only meaningful for <see cref="NotificationChannel.InApp"/> -- an email row's "read" state
    /// isn't something this codebase can observe (no open-tracking pixel/webhook), so it's left permanently
    /// false rather than faked.</summary>
    public bool IsRead { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public string? ReferenceEntityType { get; private set; }

    public Guid? ReferenceEntityId { get; private set; }

    private Notification()
    {
    }

    public static Notification Create(
        Guid recipientEmployeeId,
        NotificationType type,
        NotificationChannel channel,
        string subject,
        string body,
        string? referenceEntityType,
        Guid? referenceEntityId)
    {
        if (recipientEmployeeId == Guid.Empty)
            throw new ArgumentException("A recipient employee is required.", nameof(recipientEmployeeId));

        // See NotificationChannel's own doc comment: Sms/Push/WhatsApp have no gateway integrated in this
        // pass. Guarding here as well (not just "nobody happens to call it that way" by convention) makes
        // the scope boundary a real invariant instead of an easily-forgotten habit.
        if (channel is NotificationChannel.Sms or NotificationChannel.Push or NotificationChannel.WhatsApp)
        {
            throw new ArgumentException(
                $"Channel '{channel}' has no delivery gateway integrated in this codebase and cannot be used to create a notification.",
                nameof(channel));
        }

        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("Subject is required.", nameof(subject));

        if (string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Body is required.", nameof(body));

        return new Notification
        {
            RecipientEmployeeId = recipientEmployeeId,
            Type = type,
            Channel = channel,
            Subject = subject.Trim(),
            Body = body.Trim(),
            Status = NotificationDeliveryStatus.Pending,
            IsRead = false,
            ReferenceEntityType = string.IsNullOrWhiteSpace(referenceEntityType) ? null : referenceEntityType.Trim(),
            ReferenceEntityId = referenceEntityId
        };
    }

    public void MarkSent(DateTimeOffset sentAt)
    {
        if (Status != NotificationDeliveryStatus.Pending)
            throw new InvalidOperationException("Only a pending notification can be marked sent.");

        Status = NotificationDeliveryStatus.Sent;
        SentAt = sentAt;
    }

    public void MarkFailed()
    {
        if (Status != NotificationDeliveryStatus.Pending)
            throw new InvalidOperationException("Only a pending notification can be marked failed.");

        Status = NotificationDeliveryStatus.Failed;
    }

    public void MarkRead(DateTimeOffset readAt)
    {
        if (Channel != NotificationChannel.InApp)
            throw new InvalidOperationException("Only an in-app notification can be marked read.");

        if (IsRead)
            throw new InvalidOperationException("This notification has already been read.");

        IsRead = true;
        ReadAt = readAt;
    }
}
