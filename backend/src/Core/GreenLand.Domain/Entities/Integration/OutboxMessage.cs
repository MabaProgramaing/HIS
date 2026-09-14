using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

public enum OutboxMessageStatus
{
    Pending = 1,
    Published = 2,
    Failed = 3,
}

/// <summary>
/// Transactional outbox row (spec §40.1): an integration event persisted in the SAME database
/// transaction as the business change that produced it, so the event can never be lost even if the
/// downstream transport is unavailable. The publisher drains Pending rows and marks them Published;
/// a failed publish leaves the row retriable with an incremented attempt count. Today the drain is
/// in-process (matching the rest of the codebase), but the table + envelope are shaped so a real
/// async publisher drops in without touching domain code.
/// </summary>
public sealed class OutboxMessage : AuditableEntity
{
    /// <summary>Globally unique event identity for consumer-side deduplication (spec §4.1 EventId).</summary>
    public Guid EventId { get; private set; }

    /// <summary>Stable versioned name, e.g. <c>Inventory.PurchaseOrder.Submitted.v1</c> (spec §4.1 EventType).</summary>
    public string EventType { get; private set; } = null!;

    public int SchemaVersion { get; private set; }

    public string AggregateType { get; private set; } = null!;

    public Guid AggregateId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public Guid CorrelationId { get; private set; }

    public Guid? CausationId { get; private set; }

    public Guid? ActorId { get; private set; }

    /// <summary>JSON payload — minimal business facts only; no unrelated clinical/sensitive data (spec §4.1 Payload).</summary>
    public string Payload { get; private set; } = null!;

    public DateTimeOffset OccurredAt { get; private set; }

    public OutboxMessageStatus Status { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public string? Error { get; private set; }

    private OutboxMessage()
    {
    }

    public static OutboxMessage Create(
        Guid eventId,
        string eventType,
        int schemaVersion,
        string aggregateType,
        Guid aggregateId,
        Guid correlationId,
        string payload,
        DateTimeOffset occurredAt,
        Guid? facilityId = null,
        Guid? causationId = null,
        Guid? actorId = null)
    {
        if (eventId == Guid.Empty)
            throw new ArgumentException("Event id is required.", nameof(eventId));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(aggregateType))
            throw new ArgumentException("Aggregate type is required.", nameof(aggregateType));

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Payload is required.", nameof(payload));

        return new OutboxMessage
        {
            EventId = eventId,
            EventType = eventType.Trim(),
            SchemaVersion = schemaVersion,
            AggregateType = aggregateType.Trim(),
            AggregateId = aggregateId,
            FacilityId = facilityId,
            CorrelationId = correlationId,
            CausationId = causationId,
            ActorId = actorId,
            Payload = payload,
            OccurredAt = occurredAt,
            Status = OutboxMessageStatus.Pending,
            AttemptCount = 0,
        };
    }

    /// <summary>
    /// Sets the facility once it is known (HIS-059): a row staged in the aggregate's own save may
    /// carry no facility yet because finding it needs a lookup the interceptor must not run; the
    /// post-commit handler resolves it and writes it here before marking the row published.
    /// </summary>
    public void AssignFacility(Guid? facilityId)
    {
        if (facilityId is not null)
            FacilityId = facilityId;
    }

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        Status = OutboxMessageStatus.Published;
        AttemptCount++;
        LastAttemptAt = publishedAt;
        PublishedAt = publishedAt;
        Error = null;
    }

    public void MarkFailed(DateTimeOffset attemptedAt, string error)
    {
        Status = OutboxMessageStatus.Failed;
        AttemptCount++;
        LastAttemptAt = attemptedAt;
        Error = error;
    }
}
