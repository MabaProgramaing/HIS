using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Alerting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Integration;

namespace GreenLand.Application.Features.Alerting;

/// <summary>The module an alertable event belongs to; the rules page groups the catalogue by it.</summary>
public enum AlertModule
{
    Inventory = 1,
    Pharmacy = 2,
}

/// <summary>
/// Which events are worth telling a person about, across modules, and how to word them.
///
/// Grew out of the inventory-only catalogue (HIS-041) when pharmacy needed the same routing
/// (HIS-057): a recall follow-up, a restricted antimicrobial, a declared shortage, an opened
/// controlled-drug discrepancy. One catalogue and one handler, so a second module did not mean a
/// second notification engine with its own rules table and its own idea of "who to tell".
///
/// Deliberately a short list rather than every event type. Most integration events exist to carry a
/// fact to another system — a purchase order was approved, a charge was raised — and notifying a
/// human about each would produce an alert stream nobody reads, which is the same as no alerts at
/// all but noisier. The ones here share a property: something is wrong now, or will be soon, and a
/// person has to act.
/// </summary>
public static class AlertCatalog
{
    private sealed record Entry(string EventType, string Title, AlertModule Module, Func<IntegrationEvent, string?> DeepLink);

    private static readonly IReadOnlyList<Entry> Entries =
    [
        new(InventoryEventTypes.StockLowDetected, "Stock below its reorder point", AlertModule.Inventory, _ => "/inventory/warehouse-shortages"),
        new(InventoryEventTypes.ItemExpiringSoon, "Stock approaching expiry", AlertModule.Inventory, _ => "/inventory/expiring-stock"),
        new(InventoryEventTypes.TemperatureExcursionDetected, "Cold-chain temperature excursion", AlertModule.Inventory, _ => "/inventory/cold-chain"),
        new(InventoryEventTypes.ProductRecallActivated, "Product recall activated", AlertModule.Inventory, m => $"/inventory/recalls/{m.AggregateId}"),
        new(InventoryEventTypes.MinimumShelfLifeViolationDetected, "Batch below minimum shelf life", AlertModule.Inventory, _ => "/inventory/expiring-stock"),
        new(InventoryEventTypes.ReceiptDiscrepancyDetected, "Goods receipt discrepancy", AlertModule.Inventory, m => $"/inventory/goods-receipts/{m.AggregateId}"),
        new(InventoryEventTypes.KanbanBinEmptied, "Kanban bin empty", AlertModule.Inventory, _ => "/inventory/replenishment"),

        new(PharmacyEventTypes.RecallFollowUpCreated, "Recall reached a patient: follow-up to record", AlertModule.Pharmacy,
            m => m.Payload.TryGetValue("productRecallId", out var recall) ? $"/pharmacy/recalls?recall={recall}" : "/pharmacy/recalls"),
        new(PharmacyEventTypes.RestrictedAntimicrobialRequested, "Restricted antimicrobial ordered: stewardship authorization needed", AlertModule.Pharmacy,
            m => $"/pharmacy/queue/{m.AggregateId}"),
        new(PharmacyEventTypes.ShortageDeclared, "Medication shortage declared", AlertModule.Pharmacy, _ => "/pharmacy/shortages"),
        new(PharmacyEventTypes.ControlledDrugDiscrepancyOpened, "Controlled-drug discrepancy opened", AlertModule.Pharmacy, _ => "/pharmacy/controlled"),
        // HIS-120: the escalation goes to whoever the alert rule names, which is a role. There is no
        // on-duty roster to send to -- HIS-091 hit the same wall for STAT orders and said so.
        new(PharmacyEventTypes.FirstDoseOverdue, "First dose overdue: the patient has not had it yet", AlertModule.Pharmacy, _ => "/pharmacy/doses/first-dose"),
    ];

    private static readonly Dictionary<string, Entry> ByType = Entries.ToDictionary(e => e.EventType, StringComparer.OrdinalIgnoreCase);

    public static bool IsAlertable(string eventType) => ByType.ContainsKey(eventType);

    /// <summary>The alertable events with their titles and modules, in catalogue order, for the rules page to offer.</summary>
    public static IReadOnlyList<AlertEventTypeDto> EventTypes { get; } =
        Entries.Select(e => new AlertEventTypeDto(e.EventType, e.Title, e.Module.ToString())).ToList();

    public static IReadOnlyList<AlertEventTypeDto> EventTypesFor(AlertModule module) =>
        EventTypes.Where(e => e.Module == module.ToString()).ToList();

    public static AlertModule? ModuleFor(string eventType) =>
        ByType.TryGetValue(eventType, out var entry) ? entry.Module : null;

    public static string TitleFor(string eventType) =>
        ByType.TryGetValue(eventType, out var entry) ? entry.Title : "Alert";

    /// <summary>
    /// The message key a client renders the title as -- the event type without its version and dots:
    /// "Inventory.Stock.LowDetected.v1" -> "alertInventoryStockLowDetected". Null for an uncatalogued type,
    /// which then shows the stored English.
    /// </summary>
    public static string? TitleKeyFor(string eventType)
    {
        if (!ByType.ContainsKey(eventType))
            return null;

        var parts = eventType.Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !System.Text.RegularExpressions.Regex.IsMatch(part, "^v[0-9]+$"));
        return "alert" + string.Concat(parts);
    }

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
    public static string? DeepLinkFor(IntegrationEvent message) =>
        ByType.TryGetValue(message.EventType, out var entry) ? entry.DeepLink(message) : null;
}
