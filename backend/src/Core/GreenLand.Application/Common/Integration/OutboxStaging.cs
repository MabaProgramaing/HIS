using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Application.Common.Integration;

/// <summary>
/// Resolves the facility an integration event belongs to after the aggregate has been saved --
/// for the events whose facility is a lookup away (a pharmacy location's warehouse, say) rather
/// than a field on the domain event. Runs in the post-commit handler, on the same context, and
/// the answer is written onto the outbox row before it is marked published.
/// </summary>
public delegate Task<Guid?> FacilityResolver(IApplicationDbContext dbContext, CancellationToken cancellationToken);

/// <summary>
/// What a module's envelope catalogue produces for a domain event: the envelope itself, complete
/// but for a facility that may still need looking up.
/// </summary>
public sealed record StagedIntegrationEvent(IntegrationEvent Envelope, FacilityResolver? ResolveFacility = null);

/// <summary>
/// One module's table of domain event → integration envelope (HIS-049 inventory, HIS-059 pharmacy).
/// Registered as a singleton; the outbox interceptor asks each in turn and the first that knows the
/// event wins. A domain event no source knows is not an integration event and is left alone.
/// </summary>
public interface IIntegrationEnvelopeSource
{
    /// <summary>Every domain event type this source maps.</summary>
    IReadOnlyCollection<Type> MappedEventTypes { get; }

    bool TryBuild(IDomainEvent domainEvent, ICorrelationContext correlation, ICurrentUserService currentUser, out StagedIntegrationEvent? staged);
}

/// <summary>
/// The outbox rows staged for the current request's domain events, shared between the
/// saving-changes interceptor that writes them and the post-commit handlers that deliver them.
///
/// Scoped: one per request, like the DbContext whose change tracker holds the rows. Keyed by the
/// domain event instance itself -- the same object travels from the aggregate through the
/// interceptor to the handler, and domain events carry no id of their own.
/// </summary>
public interface IOutboxStaging
{
    /// <summary>The interceptor: this event's row is in the change tracker, about to be saved with the aggregate.</summary>
    void Stage(IDomainEvent domainEvent, StagedIntegrationEvent staged, OutboxMessage row);

    /// <summary>Whether <see cref="Stage"/> was already called for this event (a save that is being retried).</summary>
    bool IsStaged(IDomainEvent domainEvent);

    /// <summary>The handler: take the staged row for this event, once; false when nothing was staged.</summary>
    bool TryClaim(IDomainEvent domainEvent, out StagedIntegrationEvent staged, out OutboxMessage row);
}

public sealed class OutboxStaging : IOutboxStaging
{
    private readonly Dictionary<IDomainEvent, (StagedIntegrationEvent Staged, OutboxMessage Row)> _staged =
        new(ReferenceEqualityComparer.Instance);

    public void Stage(IDomainEvent domainEvent, StagedIntegrationEvent staged, OutboxMessage row) =>
        _staged[domainEvent] = (staged, row);

    public bool IsStaged(IDomainEvent domainEvent) => _staged.ContainsKey(domainEvent);

    public bool TryClaim(IDomainEvent domainEvent, out StagedIntegrationEvent staged, out OutboxMessage row)
    {
        if (_staged.Remove(domainEvent, out var entry))
        {
            (staged, row) = entry;
            return true;
        }

        staged = null!;
        row = null!;
        return false;
    }
}

/// <summary>What a <c>*ToOutboxHandler</c> does with its domain event after the aggregate is saved.</summary>
public interface IDomainEventOutboxPublisher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Delivers a domain event's integration event in-process and settles its outbox row.
///
/// Two paths, one outcome (HIS-049 for inventory, HIS-059 for pharmacy):
///
/// <list type="bullet">
///   <item><b>Staged</b> -- the usual case. <c>OutboxSavingChangesInterceptor</c> built the envelope
///   and added the <see cref="OutboxMessage"/> row to the change tracker in <c>SavingChanges</c>, so
///   the row went to the database in the same statement batch as the aggregate and commits with
///   it. This publisher then resolves the facility if the envelope still needs one, publishes the
///   <see cref="IntegrationEventNotification"/> in-process, marks the row Published, and saves that
///   mark. The save is nested inside the aggregate's <c>SavedChangesAsync</c>, which the in-process
///   subscribers already do (<c>AlertEventToNotificationHandler</c>); without it the row stays
///   Pending and <c>OutboxDispatcher</c> would deliver it a second time.</item>
///   <item><b>Not staged</b> -- the event was raised outside a tracked aggregate, or the context
///   runs without the interceptor (tests that build their own). The old path: build the envelope
///   here and hand it to <see cref="IIntegrationEventPublisher"/>, which stages the row in the
///   caller's transaction and delivers in-process.</item>
/// </list>
///
/// Before HIS-049 only the second path existed, and its row was added to the change tracker after
/// the aggregate's SaveChanges with nothing guaranteed to save it again: audited commands got it
/// saved by <c>AuditLoggingBehavior</c>'s own SaveChanges, by accident; the system-dispatched and
/// device-traffic commands lost every integration event they raised.
/// </summary>
public sealed class DomainEventOutboxPublisher(
    IIntegrationEventPublisher publisher,
    IOutboxStaging staging,
    IEnumerable<IIntegrationEnvelopeSource> sources,
    IPublisher mediator,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICorrelationContext correlation,
    ICurrentUserService currentUser)
    : IDomainEventOutboxPublisher
{
    public async Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (staging.TryClaim(domainEvent, out var staged, out var row))
        {
            var envelope = staged.Envelope;

            if (staged.ResolveFacility is { } resolve && envelope.FacilityId is null)
            {
                var facilityId = await resolve(dbContext, cancellationToken);
                envelope = envelope with { FacilityId = facilityId };
                row.AssignFacility(facilityId);
            }

            await mediator.Publish(new IntegrationEventNotification(envelope), cancellationToken);

            row.MarkPublished(dateTimeProvider.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var built = TryBuild(domainEvent);

        if (built is null)
        {
            throw new InvalidOperationException(
                $"{domainEvent.GetType().Name} reached an outbox handler but no {nameof(IIntegrationEnvelopeSource)} has an envelope for it.");
        }

        var fallback = built.Envelope;

        if (built.ResolveFacility is { } resolveLate && fallback.FacilityId is null)
            fallback = fallback with { FacilityId = await resolveLate(dbContext, cancellationToken) };

        await publisher.PublishAsync(fallback, cancellationToken);
    }

    private StagedIntegrationEvent? TryBuild(IDomainEvent domainEvent)
    {
        foreach (var source in sources)
        {
            if (source.TryBuild(domainEvent, correlation, currentUser, out var staged))
                return staged;
        }

        return null;
    }
}
