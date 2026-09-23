using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Who should be told when a given inventory event happens.
///
/// This is the piece that was missing rather than the events themselves. Some forty inventory domain
/// events are raised, enveloped and written to the outbox already — low stock, expiry approaching,
/// temperature excursion, shipment delayed, recall activated — and every one of them was consumed by
/// nobody. Detection thresholds existed too (<see cref="StockParLevel.ReorderPoint"/>,
/// <see cref="WarehouseLocation.MinTemperatureCelsius"/>). What did not exist was any statement of
/// who to tell, so nothing was ever told to anyone.
///
/// Recipients are a role rather than a person, because the answer to "who watches expiry in the
/// pharmacy store" is a job, not an individual, and individuals change. A null
/// <see cref="FacilityId"/> is the fallback that applies wherever a facility has no rule of its own,
/// matching the convention used by <see cref="InventoryPostingAccountMap"/>.
/// </summary>
public sealed class InventoryAlertRule : AuditableEntity
{
    /// <summary>The integration event type this rule reacts to, e.g. <c>Inventory.Stock.LowDetected.v1</c>.</summary>
    public string EventType { get; private set; } = null!;

    /// <summary>Null means this rule applies wherever a facility has none of its own.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>The role whose holders are notified.</summary>
    public Guid RecipientRoleId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private InventoryAlertRule()
    {
    }

    public static InventoryAlertRule Create(string eventType, Guid recipientRoleId, Guid? facilityId = null)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("An alert rule needs the event type it reacts to.", nameof(eventType));

        if (recipientRoleId == Guid.Empty)
            throw new ArgumentException("An alert rule needs someone to notify.", nameof(recipientRoleId));

        return new InventoryAlertRule
        {
            EventType = eventType.Trim(),
            RecipientRoleId = recipientRoleId,
            FacilityId = facilityId,
        };
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
