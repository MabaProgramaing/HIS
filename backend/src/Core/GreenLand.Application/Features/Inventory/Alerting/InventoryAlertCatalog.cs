using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Integration;

namespace GreenLand.Application.Features.Inventory.Alerting;

/// <summary>
/// Which inventory events are worth telling a person about, and how to word them.
///
/// Deliberately a short list rather than all forty-odd event types. Most inventory events exist to
/// carry a fact to another system — a purchase order was approved, a reservation was released — and
/// notifying a human about each would produce an alert stream nobody reads, which is the same as no
/// alerts at all but noisier. The ones here share a property: something is wrong now, or will be
/// soon, and a person has to act.
/// </summary>
public static class InventoryAlertCatalog
{
    private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
    {
        [InventoryEventTypes.StockLowDetected] = "Stock below its reorder point",
        [InventoryEventTypes.ItemExpiringSoon] = "Stock approaching expiry",
        [InventoryEventTypes.TemperatureExcursionDetected] = "Cold-chain temperature excursion",
        [InventoryEventTypes.ProductRecallActivated] = "Product recall activated",
        [InventoryEventTypes.MinimumShelfLifeViolationDetected] = "Batch below minimum shelf life",
        [InventoryEventTypes.ReceiptDiscrepancyDetected] = "Goods receipt discrepancy",
        [InventoryEventTypes.KanbanBinEmptied] = "Kanban bin empty",
    };

    public static bool IsAlertable(string eventType) => Titles.ContainsKey(eventType);

    /// <summary>The alertable events with their titles, in catalog order, for the rules page to offer.</summary>
    public static IReadOnlyList<AlertEventTypeDto> EventTypes { get; } =
        Titles.Select(t => new AlertEventTypeDto(t.Key, t.Value)).ToList();

    public static string TitleFor(string eventType) =>
        Titles.TryGetValue(eventType, out var title) ? title : "Inventory alert";

    /// <summary>
    /// The payload, rendered plainly. Envelopes carry only identifiers and minimal business facts by
    /// design (spec §4.1, §41), so this deliberately does not go looking up names — an alert body is
    /// not the place to start joining across the module, and a notification must never become a
    /// second copy of data that has a home already.
    /// </summary>
    public static string BodyFor(IntegrationEvent message)
    {
        var facts = message.Payload
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{p.Key}: {p.Value}");

        var detail = string.Join(", ", facts);

        return string.IsNullOrWhiteSpace(detail)
            ? $"{message.AggregateType} {message.AggregateId}"
            : detail;
    }

    /// <summary>Where the recipient should land. Null when the event has no single screen to open.</summary>
    public static string? DeepLinkFor(IntegrationEvent message) => message.EventType switch
    {
        InventoryEventTypes.StockLowDetected => "/inventory/warehouse-shortages",
        InventoryEventTypes.ItemExpiringSoon => "/inventory/expiring-stock",
        InventoryEventTypes.MinimumShelfLifeViolationDetected => "/inventory/expiring-stock",
        InventoryEventTypes.TemperatureExcursionDetected => "/inventory/cold-chain",
        InventoryEventTypes.ProductRecallActivated => $"/inventory/recalls/{message.AggregateId}",
        InventoryEventTypes.ReceiptDiscrepancyDetected => $"/inventory/goods-receipts/{message.AggregateId}",
        InventoryEventTypes.KanbanBinEmptied => "/inventory/replenishment",
        _ => null,
    };
}
