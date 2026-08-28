using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a receipt closes against a purchase order that still has open quantity (spec §6.7,
/// §36). Distinct from <see cref="GoodsReceivedDomainEvent"/>: procurement follow-up cares about
/// what the supplier still owes, which only a partial delivery leaves outstanding.
/// </summary>
public sealed class PartialReceiptRecordedDomainEvent(
    Guid goodsReceiptId, string number, Guid purchaseOrderId, decimal openQuantity) : IDomainEvent
{
    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    /// <summary>Quantity the supplier still owes across the whole order after this receipt.</summary>
    public decimal OpenQuantity { get; } = openQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
