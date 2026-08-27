using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when a goods receipt is confirmed against a purchase order (spec §36, §6.7).</summary>
public sealed class GoodsReceivedDomainEvent(Guid goodsReceiptId, string number, Guid purchaseOrderId, Guid warehouseId, int lineCount)
    : IDomainEvent
{
    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public Guid WarehouseId { get; } = warehouseId;

    public int LineCount { get; } = lineCount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
