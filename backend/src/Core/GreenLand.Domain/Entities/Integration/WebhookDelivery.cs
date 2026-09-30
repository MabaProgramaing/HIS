using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

public enum WebhookDeliveryStatus
{
    /// <summary>Waiting for its first attempt, or for the next one after a failure.</summary>
    Pending = 0,

    Delivered = 1,

    /// <summary>Gave up after the last attempt; a person can put it back with <see cref="WebhookDelivery.Requeue"/>.</summary>
    Failed = 2,
}

/// <summary>
/// One event owed to one subscription. Written in the same transaction as the business change that caused it,
/// so an invoice that posts always leaves a delivery behind, and delivered later by a background worker with
/// growing pauses between attempts (spec §98). The payload is fixed at fan-out time: a retry sends exactly what
/// the first attempt sent, and <see cref="EventId"/> lets the receiver discard a duplicate.
/// </summary>
public sealed class WebhookDelivery : AuditableEntity
{
    /// <summary>First attempt plus retries. After this many the delivery is parked as <see cref="WebhookDeliveryStatus.Failed"/>.</summary>
    public const int MaxAttempts = 6;

    /// <summary>The pause after attempt n (1-based) fails: a flaky receiver is retried soon, a dead one is not hammered.</summary>
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2), TimeSpan.FromHours(6),
    ];

    public Guid WebhookSubscriptionId { get; private set; }

    /// <summary>The integration event this came from. Sent to the receiver so it can de-duplicate.</summary>
    public Guid EventId { get; private set; }

    public string EventType { get; private set; } = null!;

    /// <summary>The exact JSON body that is sent, and that the signature covers.</summary>
    public string Payload { get; private set; } = null!;

    public WebhookDeliveryStatus Status { get; private set; } = WebhookDeliveryStatus.Pending;

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public int? LastStatusCode { get; private set; }

    public string? LastError { get; private set; }

    private WebhookDelivery()
    {
    }

    public static WebhookDelivery Queue(Guid subscriptionId, Guid eventId, string eventType, string payload, DateTimeOffset now)
    {
        if (subscriptionId == Guid.Empty)
            throw new ArgumentException("Subscription is required.", nameof(subscriptionId));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Payload is required.", nameof(payload));

        return new WebhookDelivery
        {
            WebhookSubscriptionId = subscriptionId,
            EventId = eventId,
            EventType = eventType,
            Payload = payload,
            NextAttemptAt = now,
        };
    }

    public bool IsDue(DateTimeOffset now) => Status == WebhookDeliveryStatus.Pending && NextAttemptAt <= now;

    public void RecordSuccess(int statusCode, DateTimeOffset at)
    {
        EnsurePending();

        Attempts++;
        LastAttemptAt = at;
        LastStatusCode = statusCode;
        LastError = null;
        DeliveredAt = at;
        Status = WebhookDeliveryStatus.Delivered;
    }

    /// <summary>Records a failed attempt and either schedules the next or, on the last, gives up.</summary>
    public void RecordFailure(int? statusCode, string error, DateTimeOffset at)
    {
        EnsurePending();

        Attempts++;
        LastAttemptAt = at;
        LastStatusCode = statusCode;
        LastError = error.Length > 500 ? error[..500] : error;

        if (Attempts >= MaxAttempts)
        {
            Status = WebhookDeliveryStatus.Failed;
            return;
        }

        NextAttemptAt = at + Backoff[Math.Min(Attempts, Backoff.Length) - 1];
    }

    /// <summary>Parks a delivery without an attempt, e.g. because its subscription was switched off; it can be requeued later.</summary>
    public void Abandon(string reason, DateTimeOffset at)
    {
        EnsurePending();

        LastAttemptAt = at;
        LastError = reason.Length > 500 ? reason[..500] : reason;
        Status = WebhookDeliveryStatus.Failed;
    }

    /// <summary>Puts a parked delivery back in the queue for a fresh run of attempts.</summary>
    public void Requeue(DateTimeOffset now)
    {
        if (Status != WebhookDeliveryStatus.Failed)
            throw new InvalidOperationException("Only a failed delivery can be requeued.");

        Status = WebhookDeliveryStatus.Pending;
        Attempts = 0;
        NextAttemptAt = now;
    }

    private void EnsurePending()
    {
        if (Status != WebhookDeliveryStatus.Pending)
            throw new InvalidOperationException($"A {Status} delivery cannot be attempted again.");
    }
}
