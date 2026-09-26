using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

public enum OutboxMessageStatus
{
    Pending = 1,
    Published = 2,

    /// <summary>Retriable. The dispatcher will pick it up again once <c>NextAttemptAt</c> has passed.</summary>
    Failed = 3,

    /// <summary>
    /// Terminal (HIS-155). The attempt budget is spent and nothing will try again, so the row is a
    /// standing exception waiting for a person rather than a queue entry waiting for a retry.
    /// </summary>
    DeadLettered = 4,
}

/// <summary>
/// Transactional outbox row (spec §40.1): an integration event persisted in the SAME database
/// transaction as the business change that produced it, so the event can never be lost even if the
/// downstream transport is unavailable. The publisher drains Pending rows and marks them Published;
/// a failed publish leaves the row retriable with an incremented attempt count. Today the drain is
/// in-process (matching the rest of the codebase), but the table + envelope are shaped so a real
/// async publisher drops in without touching domain code.
///
/// <para>
/// <b>Since HIS-155 a message that cannot succeed stops being retried.</b> Before that,
/// <c>MarkFailed</c> incremented the attempt count and nothing else — there was no budget, no backoff
/// and no terminal state, so a poison row was retried <b>forever</b>. The failure mode was never
/// "charges are lost"; it was <b>blockage and backlog</b>, a row spinning in its own loop with nothing
/// to lift it out and no signal that anything was wrong.
/// </para>
///
/// <para>
/// <b>Why that matters more here than it looks.</b> This outbox is not only notifications.
/// <c>DispenseLineChargedDomainEvent</c> and its reversal/return credits each have exactly one
/// consumer — an outbox handler — and there is no patient-billing module to fall back on, so the
/// outbox is the whole road out of the building. The asymmetry is the argument for a threshold: a
/// stuck <b>charge</b> is unbilled revenue someone finds at a month-end reconciliation; a stuck
/// <b>credit</b> is <b>a patient billed for a drug they handed back</b>, found by the patient.
/// <b>Any dead-lettered <c>Pharmacy.Dispense*</c> message is a financial exception, not a retry.</b>
/// </para>
///
/// <para>
/// The budget and the curve are <b>copied from <c>WorkflowNotificationDelivery</c></b>, which already
/// had this and had it right, rather than invented here — two retry conventions in one codebase is
/// how they drift.
/// </para>
/// </summary>
public sealed class OutboxMessage : AuditableEntity
{
    /// <summary>Copied from <c>WorkflowNotificationDelivery.MaxAttempts</c>, deliberately the same number.</summary>
    private const int MaxAttempts = 5;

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

    /// <summary>
    /// When this row becomes eligible again. Null means "now" — a row that has never failed, or one
    /// that is <see cref="OutboxMessageStatus.DeadLettered"/> and will never be due at all (HIS-155).
    /// </summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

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

    /// <summary>
    /// Puts a row back in front of the dispatcher (HIS-156). Used to re-drive a movement whose posting was
    /// skipped because bookkeeping was unconfigured at the time, and for lifting a message out of
    /// <see cref="OutboxMessageStatus.DeadLettered"/> once whatever blocked it is fixed.
    ///
    /// <para>
    /// The attempt count is deliberately <b>reset</b>, not preserved: a re-drive is a new decision by a
    /// person who believes the cause is fixed, so it deserves a full budget rather than the one attempt
    /// left over from the failure that led here. The backoff is cleared so it runs on the next sweep.
    /// </para>
    /// </summary>
    public void MarkForRedelivery()
    {
        Status = OutboxMessageStatus.Pending;
        AttemptCount = 0;
        NextAttemptAt = null;
        Error = null;
    }

    /// <summary>Whether the dispatcher should try this row now. Mirrors <c>WorkflowNotificationDelivery.IsDue</c>.</summary>
    public bool IsDue(DateTimeOffset now) =>
        Status is OutboxMessageStatus.Pending or OutboxMessageStatus.Failed
        && (NextAttemptAt is null || NextAttemptAt <= now);

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        Status = OutboxMessageStatus.Published;
        AttemptCount++;
        LastAttemptAt = publishedAt;
        PublishedAt = publishedAt;
        Error = null;
        NextAttemptAt = null;
    }

    /// <summary>
    /// Records a failed attempt with exponential backoff; dead-letters once the attempt budget is spent
    /// (HIS-155). The shape, the budget and the curve are <c>WorkflowNotificationDelivery.MarkFailedAttempt</c>'s.
    /// </summary>
    public void MarkFailed(DateTimeOffset attemptedAt, string error)
    {
        AttemptCount++;
        LastAttemptAt = attemptedAt;
        Error = error;

        if (AttemptCount >= MaxAttempts)
        {
            // Terminal: no further attempt, and NextAttemptAt is cleared so no query can ever select it
            // as due. Getting it out is a person's decision, not a timer's.
            Status = OutboxMessageStatus.DeadLettered;
            NextAttemptAt = null;
            return;
        }

        Status = OutboxMessageStatus.Failed;
        NextAttemptAt = attemptedAt.AddMinutes(Math.Pow(2, AttemptCount));
    }
}
