using System.Text.Json;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Writes the outbox row for every inventory integration event in the same SaveChanges as the
/// aggregate that raised it (HIS-049).
///
/// Runs in <c>SavingChanges</c>, before the statements go to the database: for each pending domain
/// event on a tracked aggregate that <see cref="InventoryIntegrationEnvelopes"/> knows, it builds
/// the envelope, adds the <see cref="OutboxMessage"/> row to the change tracker -- so the row is in
/// this save's batch and commits or rolls back with the business change -- and records the pair in
/// <see cref="IInventoryOutboxStaging"/> for the post-commit handler, which delivers in-process and
/// marks the row instead of writing a second one.
///
/// Must be registered before <see cref="DispatchDomainEventsInterceptor"/>: that one clears the
/// aggregates' events in <c>SavedChanges</c>, and this one needs to see them first. A domain event
/// with no envelope (an intra-module event, or another module's) is left alone.
/// </summary>
public sealed class InventoryOutboxSavingChangesInterceptor(
    IInventoryOutboxStaging staging,
    ICorrelationContext correlation,
    ICurrentUserService currentUser)
    : SaveChangesInterceptor
{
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

            if (!InventoryIntegrationEnvelopes.TryBuild(domainEvent, correlation, currentUser, out var envelope))
                continue;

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
            staging.Stage(domainEvent, envelope, row);
        }
    }
}
