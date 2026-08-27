using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised after a purchase order is approved and may be sent to the supplier (spec §36).</summary>
public sealed class PurchaseOrderApprovedDomainEvent(Guid purchaseOrderId, string number, Guid supplierId, Guid warehouseId)
    : IDomainEvent
{
    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public string Number { get; } = number;

    public Guid SupplierId { get; } = supplierId;

    public Guid WarehouseId { get; } = warehouseId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
