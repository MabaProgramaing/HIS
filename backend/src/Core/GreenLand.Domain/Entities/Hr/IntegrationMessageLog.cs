using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A durable, queryable record of one HR domain event dispatched toward another system (spec §137
/// Integration Hub). Every one of the 7 HR domain events wired up in Phase 17 (§136) writes exactly
/// one row here through its own <c>INotificationHandler</c>, in the same post-commit MediatR dispatch
/// <see cref="Persistence.Interceptors.DispatchDomainEventsInterceptor"/> already uses for every other
/// domain-event consumer in this codebase (e.g. the EMR <c>ClinicalTimelineEvent</c> projection).
/// <para>
/// Honest scope: every dispatch in this codebase today is synchronous, in-process MediatR -- there is
/// no real network hop and no real external subscriber, so a write either completes (<see cref="IntegrationMessageStatus.Delivered"/>)
/// or the exception propagates out of <c>SaveChangesAsync</c>. <see cref="RetryCount"/> and
/// <see cref="ErrorMessage"/> exist for a future real external dispatcher to use and sit unused at
/// their defaults today; <see cref="IntegrationMessageStatus.Failed"/>/<see cref="IntegrationMessageStatus.DeadLettered"/>
/// are likewise never written by anything in this pass -- there is no real failure/retry mechanism to
/// fake. This mirrors <c>Credential</c>'s own SHA-256-hash-instead-of-e-signature precedent: build the
/// schema honestly for what exists, not a simulation of what doesn't yet.
/// </para>
/// </summary>
public sealed class IntegrationMessageLog : AuditableEntity
{
    public string SourceSystem { get; private set; } = null!;

    public string TargetSystem { get; private set; } = null!;

    public string EventType { get; private set; } = null!;

    public string Payload { get; private set; } = null!;

    public IntegrationMessageStatus Status { get; private set; }

    public int RetryCount { get; private set; }

    public string? ErrorMessage { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    private IntegrationMessageLog()
    {
    }

    public static IntegrationMessageLog Create(
        string sourceSystem,
        string targetSystem,
        string eventType,
        string payload,
        Guid correlationId,
        DateTimeOffset occurredAtUtc)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem))
            throw new ArgumentException("Source system is required.", nameof(sourceSystem));

        if (string.IsNullOrWhiteSpace(targetSystem))
            throw new ArgumentException("Target system is required.", nameof(targetSystem));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Payload is required.", nameof(payload));

        if (correlationId == Guid.Empty)
            throw new ArgumentException("A correlation id is required.", nameof(correlationId));

        return new IntegrationMessageLog
        {
            SourceSystem = sourceSystem.Trim(),
            TargetSystem = targetSystem.Trim(),
            EventType = eventType.Trim(),
            Payload = payload,
            Status = IntegrationMessageStatus.Delivered,
            RetryCount = 0,
            CorrelationId = correlationId,
            OccurredAtUtc = occurredAtUtc
        };
    }
}
