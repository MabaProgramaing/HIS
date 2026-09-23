using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when an inspection is finalised, whatever it decided (spec §6.8, §36).</summary>
public sealed class QualityInspectionCompletedDomainEvent(
    Guid qualityInspectionId,
    string number,
    Guid goodsReceiptId,
    Guid inspectorUserId,
    decimal acceptedQuantity,
    decimal rejectedQuantity,
    bool allReceiptLinesInspected) : IDomainEvent
{
    public Guid QualityInspectionId { get; } = qualityInspectionId;

    public string Number { get; } = number;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public Guid InspectorUserId { get; } = inspectorUserId;

    public decimal AcceptedQuantity { get; } = acceptedQuantity;

    public decimal RejectedQuantity { get; } = rejectedQuantity;

    /// <summary>False while some batches on the receipt are still awaiting inspection.</summary>
    public bool AllReceiptLinesInspected { get; } = allReceiptLinesInspected;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a completed inspection is undone because its goods receipt was voided. The
/// quantities are what the decision had released and rejected, now taken back — the mirror of
/// <see cref="QualityAcceptedDomainEvent"/> and <see cref="QualityRejectedDomainEvent"/> for
/// whoever acted on those (invoice matching, a supplier return raised for the rejects).
/// </summary>
public sealed class QualityInspectionReversedDomainEvent(
    Guid qualityInspectionId,
    string number,
    Guid goodsReceiptId,
    string goodsReceiptNumber,
    decimal acceptedQuantityReversed,
    decimal rejectedQuantityReversed) : IDomainEvent
{
    public Guid QualityInspectionId { get; } = qualityInspectionId;

    public string Number { get; } = number;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public string GoodsReceiptNumber { get; } = goodsReceiptNumber;

    public decimal AcceptedQuantityReversed { get; } = acceptedQuantityReversed;

    public decimal RejectedQuantityReversed { get; } = rejectedQuantityReversed;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when inspection releases quantity into usable stock (spec §6.8). Distinct from the
/// completion event: this is the one that means stock became available.
/// </summary>
public sealed class QualityAcceptedDomainEvent(
    Guid qualityInspectionId, string number, Guid goodsReceiptId, decimal acceptedQuantity) : IDomainEvent
{
    public Guid QualityInspectionId { get; } = qualityInspectionId;

    public string Number { get; } = number;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public decimal AcceptedQuantity { get; } = acceptedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised when inspection rejects quantity — procurement's cue to pursue the supplier (spec §6.8, §6.9).</summary>
public sealed class QualityRejectedDomainEvent(
    Guid qualityInspectionId, string number, Guid goodsReceiptId, decimal rejectedQuantity) : IDomainEvent
{
    public Guid QualityInspectionId { get; } = qualityInspectionId;

    public string Number { get; } = number;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public decimal RejectedQuantity { get; } = rejectedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when rejected material is held in quarantine pending a disposition decision (spec §6.8,
/// §21). Quarantined stock may yet come back; rejected-and-dispositioned stock will not.
/// </summary>
public sealed class StockQuarantinedDomainEvent(
    Guid qualityInspectionId, string number, Guid goodsReceiptId, decimal quarantinedQuantity) : IDomainEvent
{
    public Guid QualityInspectionId { get; } = qualityInspectionId;

    public string Number { get; } = number;

    public Guid GoodsReceiptId { get; } = goodsReceiptId;

    public decimal QuarantinedQuantity { get; } = quarantinedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised when quarantined stock is released back into availability (spec §21).</summary>
public sealed class QuarantineReleasedDomainEvent(
    Guid itemId, Guid warehouseId, Guid? stockLotId, decimal quantity, Guid releasedByUserId) : IDomainEvent
{
    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public Guid ReleasedByUserId { get; } = releasedByUserId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a supplier return is completed (spec §6.9, §36). Finance consumes this to raise the
/// debit note — inventory owns the movement, not the money.
/// </summary>
public sealed class SupplierReturnCompletedDomainEvent(
    Guid supplierReturnId,
    string number,
    Guid supplierId,
    Guid? goodsReceiptId,
    Guid? purchaseOrderId,
    decimal totalQuantity,
    decimal? totalValue) : IDomainEvent
{
    public Guid SupplierReturnId { get; } = supplierReturnId;

    public string Number { get; } = number;

    public Guid SupplierId { get; } = supplierId;

    public Guid? GoodsReceiptId { get; } = goodsReceiptId;

    public Guid? PurchaseOrderId { get; } = purchaseOrderId;

    public decimal TotalQuantity { get; } = totalQuantity;

    public decimal? TotalValue { get; } = totalValue;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
