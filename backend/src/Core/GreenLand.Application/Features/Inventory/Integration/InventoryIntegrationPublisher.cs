using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Integration;

/// <summary>
/// The outbox rows staged for the current request's domain events, shared between the
/// saving-changes interceptor that writes them and the post-commit handlers that deliver them.
///
/// Scoped: one per request, like the DbContext whose change tracker holds the rows. Keyed by the
/// domain event instance itself -- the same object travels from the aggregate through the
/// interceptor to the handler, and domain events carry no id of their own.
/// </summary>
public interface IInventoryOutboxStaging
{
    /// <summary>The interceptor: this event's row is in the change tracker, about to be saved with the aggregate.</summary>
    void Stage(IDomainEvent domainEvent, IntegrationEvent envelope, OutboxMessage row);

    /// <summary>Whether <see cref="Stage"/> was already called for this event (a save that is being retried).</summary>
    bool IsStaged(IDomainEvent domainEvent);

    /// <summary>The handler: take the staged row for this event, once; false when nothing was staged.</summary>
    bool TryClaim(IDomainEvent domainEvent, out IntegrationEvent envelope, out OutboxMessage row);
}

public sealed class InventoryOutboxStaging : IInventoryOutboxStaging
{
    private readonly Dictionary<IDomainEvent, (IntegrationEvent Envelope, OutboxMessage Row)> _staged =
        new(ReferenceEqualityComparer.Instance);

    public void Stage(IDomainEvent domainEvent, IntegrationEvent envelope, OutboxMessage row) =>
        _staged[domainEvent] = (envelope, row);

    public bool IsStaged(IDomainEvent domainEvent) => _staged.ContainsKey(domainEvent);

    public bool TryClaim(IDomainEvent domainEvent, out IntegrationEvent envelope, out OutboxMessage row)
    {
        if (_staged.Remove(domainEvent, out var staged))
        {
            (envelope, row) = staged;
            return true;
        }

        envelope = null!;
        row = null!;
        return false;
    }
}

/// <summary>What a <c>*ToOutboxHandler</c> does with its domain event after the aggregate is saved.</summary>
public interface IInventoryIntegrationPublisher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Delivers an inventory domain event's integration event in-process and settles its outbox row.
///
/// Two paths, one outcome (HIS-049):
///
/// <list type="bullet">
///   <item><b>Staged</b> -- the usual case. <c>InventoryOutboxSavingChangesInterceptor</c> built the
///   envelope and added the <see cref="OutboxMessage"/> row to the change tracker in
///   <c>SavingChanges</c>, so the row went to the database in the same statement batch as the
///   aggregate and commits with it. This publisher then does what <c>InProcessIntegrationEventPublisher</c>
///   does after staging: publishes the <see cref="IntegrationEventNotification"/> in-process, marks the
///   row Published, and saves that mark. The save is nested inside the aggregate's
///   <c>SavedChangesAsync</c>, which the in-process subscribers already do
///   (<c>InventoryEventToNotificationHandler</c>); without it the row stays Pending and
///   <c>OutboxDispatcher</c> would deliver it a second time.</item>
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
public sealed class InventoryIntegrationPublisher(
    IIntegrationEventPublisher publisher,
    IInventoryOutboxStaging staging,
    IPublisher mediator,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICorrelationContext correlation,
    ICurrentUserService currentUser)
    : IInventoryIntegrationPublisher
{
    public async Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (staging.TryClaim(domainEvent, out var envelope, out var row))
        {
            await mediator.Publish(new IntegrationEventNotification(envelope), cancellationToken);

            row.MarkPublished(dateTimeProvider.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        if (!InventoryIntegrationEnvelopes.TryBuild(domainEvent, correlation, currentUser, out var built))
        {
            throw new InvalidOperationException(
                $"{domainEvent.GetType().Name} reached an outbox handler but has no envelope in {nameof(InventoryIntegrationEnvelopes)}.");
        }

        await publisher.PublishAsync(built, cancellationToken);
    }
}
