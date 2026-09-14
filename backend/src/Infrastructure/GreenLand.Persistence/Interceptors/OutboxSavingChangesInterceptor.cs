using System.Text.Json;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Writes the outbox row for every catalogued integration event in the same SaveChanges as the
/// aggregate that raised it (HIS-049 for inventory; HIS-059 generalised it to every module that
/// registers an <see cref="IIntegrationEnvelopeSource"/> -- inventory and pharmacy today).
///
/// Runs in <c>SavingChanges</c>, before the statements go to the database: for each pending domain
/// event on a tracked aggregate that a source knows, it builds the envelope, adds the
/// <see cref="OutboxMessage"/> row to the change tracker -- so the row is in this save's batch and
/// commits or rolls back with the business change -- and records the pair in
/// <see cref="IOutboxStaging"/> for the post-commit handler, which delivers in-process and marks
/// the row instead of writing a second one.
///
/// Nothing is queried here. An envelope whose facility needs a lookup (a pharmacy location's
/// warehouse) is staged without it and carries a <see cref="FacilityResolver"/>; the post-commit
/// publisher runs that on the same context and writes the answer onto the row. A save that never
/// reaches its handler therefore leaves a row with no facility -- delivered group-wide by the
/// dispatcher, never lost.
///
/// Must be registered before <see cref="DispatchDomainEventsInterceptor"/>: that one clears the
/// aggregates' events in <c>SavedChanges</c>, and this one needs to see them first. A domain event
/// with no envelope in any source (an intra-module event, or a module not yet on this path) is
/// left alone.
/// </summary>
public sealed class OutboxSavingChangesInterceptor(
    IOutboxStaging staging,
    IEnumerable<IIntegrationEnvelopeSource> sources,
    ICorrelationContext correlation,
    ICurrentUserService currentUser)
    : SaveChangesInterceptor
{
    private readonly IIntegrationEnvelopeSource[] _sources = sources.ToArray();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stage(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stage(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stage(DbContext? context)
    {
        if (context is null)
            return;

        var pending = context.ChangeTracker.Entries<AuditableEntity>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Count > 0)
            .SelectMany(e => e.DomainEvents)
            .ToList();

        foreach (var domainEvent in pending)
        {
            // A save being retried by the execution strategy sees the same events again; the row
            // it added the first time is still tracked as Added and goes with this attempt.
            if (staging.IsStaged(domainEvent))
                continue;

            var staged = TryBuild(domainEvent);

            if (staged is null)
                continue;

            var envelope = staged.Envelope;

            var row = OutboxMessage.Create(
                envelope.EventId,
                envelope.EventType,
                envelope.SchemaVersion,
                envelope.AggregateType,
                envelope.AggregateId,
                envelope.CorrelationId,
                JsonSerializer.Serialize(envelope.Payload),
                envelope.OccurredAt,
                envelope.FacilityId,
                envelope.CausationId,
                envelope.ActorId);

            context.Set<OutboxMessage>().Add(row);
            staging.Stage(domainEvent, staged, row);
        }
    }

    private StagedIntegrationEvent? TryBuild(IDomainEvent domainEvent)
    {
        foreach (var source in _sources)
        {
            if (source.TryBuild(domainEvent, correlation, currentUser, out var staged))
                return staged;
        }

        return null;
    }
}
