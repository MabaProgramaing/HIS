using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.InventoryPosting;

/// <summary>
/// Inventory cost events that never reached the ledger.
///
/// The bridge deliberately does nothing when accounts, currency, rate or period are not yet configured,
/// and it records an event in the inbox only once it has been booked (or is worth nothing). The outbox row
/// is Published either way, so the two together identify exactly the events still owed to finance: a
/// Published Cost.Posted row with no inbox record.
/// </summary>
internal static class UnpostedInventoryCostEvents
{
    public static async Task<List<OutboxMessage>> LoadAsync(
        IApplicationDbContext dbContext, int max, CancellationToken cancellationToken)
    {
        var processed = (await dbContext.InboxMessages.AsNoTracking()
                .Where(i => i.Source == InventoryCostToJournalHandler.InboxSource)
                .Select(i => i.MessageId)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Ordered by Id (a time-ordered GUID) rather than OccurredAt, as the dispatcher does, because the
        // SQLite test fixture cannot ORDER BY a DateTimeOffset column and Id preserves creation order.
        var published = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType == InventoryEventTypes.InventoryCostPosted && m.Status == OutboxMessageStatus.Published)
            .OrderBy(m => m.Id)
            .ToListAsync(cancellationToken);

        return published.Where(m => !processed.Contains(m.EventId.ToString())).Take(max).ToList();
    }

    public static IntegrationEvent ToIntegrationEvent(OutboxMessage message) => new(
        message.EventId, message.EventType, message.SchemaVersion, message.OccurredAt,
        message.AggregateType, message.AggregateId, message.CorrelationId,
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(message.Payload) ?? [],
        message.FacilityId, message.CausationId, message.ActorId);
}
