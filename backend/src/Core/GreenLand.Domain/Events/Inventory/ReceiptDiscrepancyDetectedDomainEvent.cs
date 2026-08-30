using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a receiving discrepancy is recorded (spec §6.7, §14.2, §36). Procurement and quality
/// both act on this — it is what turns a dock-side observation into supplier follow-up.
/// </summary>
public sealed class ReceiptDiscrepancyDetectedDomainEvent(
    Guid goodsReceiptId,
    string number,
    Guid purchaseOrderId,
    ReceiptDiscrepancyType discrepancyType,
    string description) : IDomainEvent
{
    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public ReceiptDiscrepancyType DiscrepancyType { get; } = discrepancyType;

    public string Description { get; } = description;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
