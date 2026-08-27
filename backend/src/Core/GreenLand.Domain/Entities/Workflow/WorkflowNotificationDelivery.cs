using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// One external-channel delivery of an in-app notification (NTF-DEL-002): claimed and dispatched
/// by the email hosted service with bounded retry and dead-lettering. The recipient address is
/// snapshotted at intent time so later account edits never redirect an already-queued message.
/// </summary>
public sealed class WorkflowNotificationDelivery : AuditableEntity
{
    private const int MaxAttempts = 5;

    public Guid NotificationId { get; private set; }

    public WorkflowNotificationChannel Channel { get; private set; }

    public string RecipientAddress { get; private set; } = null!;

    public WorkflowDeliveryStatus Status { get; private set; }

    public int AttemptCount { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    private WorkflowNotificationDelivery()
    {
    }

    public static WorkflowNotificationDelivery Create(
        Guid notificationId,
        WorkflowNotificationChannel channel,
        string recipientAddress)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException("Notification id is required.", nameof(notificationId));

        if (string.IsNullOrWhiteSpace(recipientAddress))
            throw new ArgumentException("Recipient address is required.", nameof(recipientAddress));

        return new WorkflowNotificationDelivery
        {
            NotificationId = notificationId,
            Channel = channel,
            RecipientAddress = recipientAddress.Trim(),
            Status = WorkflowDeliveryStatus.Pending,
        };
    }

    public bool IsDue(DateTimeOffset now) =>
        Status is WorkflowDeliveryStatus.Pending or WorkflowDeliveryStatus.Failed
        && (NextAttemptAt is null || NextAttemptAt <= now);

    public void MarkSent(DateTimeOffset sentAt)
    {
        if (Status is not (WorkflowDeliveryStatus.Pending or WorkflowDeliveryStatus.Failed))
            throw new InvalidOperationException("Only a pending delivery can be marked sent.");

        Status = WorkflowDeliveryStatus.SentToProvider;
        SentAt = sentAt;
        AttemptCount++;
        LastError = null;
        NextAttemptAt = null;
    }

    /// <summary>Records a failed attempt with exponential backoff; dead-letters after the attempt budget (NTF-DEL-003).</summary>
    public void MarkFailedAttempt(string error, DateTimeOffset now)
    {
        if (Status is not (WorkflowDeliveryStatus.Pending or WorkflowDeliveryStatus.Failed))
            throw new InvalidOperationException("Only a pending delivery can record a failed attempt.");

        AttemptCount++;
        LastError = error.Length > 1000 ? error[..1000] : error;

        if (AttemptCount >= MaxAttempts)
        {
            Status = WorkflowDeliveryStatus.DeadLettered;
            NextAttemptAt = null;
            return;
        }

        Status = WorkflowDeliveryStatus.Failed;
        NextAttemptAt = now.AddMinutes(Math.Pow(2, AttemptCount));
    }
}
