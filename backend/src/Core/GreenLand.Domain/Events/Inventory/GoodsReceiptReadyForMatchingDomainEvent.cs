using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a receipt has been fully inspected and can therefore be matched against an invoice
/// (spec §6.10). Deliberately fires on inspection rather than on receipt: the three-way match
/// compares the invoice against what was <em>accepted</em>, which is not known until inspection ends.
/// </summary>
public sealed class GoodsReceiptReadyForMatchingDomainEvent(
    Guid goodsReceiptId,
    string number,
    Guid purchaseOrderId,
    decimal acceptedQuantity) : IDomainEvent
{
    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public string Number { get; } = number;

    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public decimal AcceptedQuantity { get; } = acceptedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
