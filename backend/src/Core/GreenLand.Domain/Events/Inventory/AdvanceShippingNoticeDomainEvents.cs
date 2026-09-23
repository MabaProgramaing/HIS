using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a supplier's shipment is announced against a purchase order (spec §6.6). The dock
/// and anyone planning space or staff for the expected date key off this.
/// </summary>
public sealed class AdvanceShippingNoticeAnnouncedDomainEvent(
    Guid advanceShippingNoticeId,
    string number,
    Guid purchaseOrderId,
    Guid supplierId,
    Guid warehouseId,
    DateOnly expectedArrivalDate,
    int lineCount,
    decimal totalAnnouncedQuantity) : IDomainEvent
{
    public Guid AdvanceShippingNoticeId { get; } = advanceShippingNoticeId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public Guid SupplierId { get; } = supplierId;

    public Guid WarehouseId { get; } = warehouseId;

    public DateOnly ExpectedArrivalDate { get; } = expectedArrivalDate;

    public int LineCount { get; } = lineCount;

    public decimal TotalAnnouncedQuantity { get; } = totalAnnouncedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised when a goods receipt is raised from an announced shipment, closing the notice.</summary>
public sealed class AdvanceShippingNoticeReceivedDomainEvent(
    Guid advanceShippingNoticeId, string number, Guid purchaseOrderId, Guid goodsReceiptId) : IDomainEvent
{
    public Guid AdvanceShippingNoticeId { get; } = advanceShippingNoticeId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
