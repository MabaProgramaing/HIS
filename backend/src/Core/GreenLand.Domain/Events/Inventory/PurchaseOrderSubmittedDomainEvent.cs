using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a purchase order leaves Draft. Marks the approval boundary the shared workflow
/// platform later orchestrates — Inventory owns the state, not the routing (spec §3.3, §6.5).
/// </summary>
public sealed class PurchaseOrderSubmittedDomainEvent(Guid purchaseOrderId, string number, Guid supplierId, Guid warehouseId)
    : IDomainEvent
{
    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public string Number { get; } = number;

    public Guid SupplierId { get; } = supplierId;

    public Guid WarehouseId { get; } = warehouseId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
