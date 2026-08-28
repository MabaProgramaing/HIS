using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Why stock is going back to the supplier (spec §6.9).</summary>
public enum SupplierReturnReason
{
    QualityRejection = 1,
    WrongItem = 2,
    Damage = 3,
    DeliveryError = 4,
    UnacceptableExpiry = 5,
    Recall = 6,
    Contractual = 7,
}

public enum SupplierReturnStatus
{
    Draft = 1,
    Completed = 2,
    Cancelled = 3,
}

/// <summary>
/// Stock going back to a supplier (spec §6.9). Completing one is what moves the quantity out of the
/// building; until then it is a plan, not a movement. The link back to the goods receipt, purchase
/// order and lot is deliberately preserved — a return is evidence in a supplier-performance and
/// traceability trail, and losing which delivery it came from would break both.
/// </summary>
public sealed class SupplierReturn : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>The delivery this stock arrived on. Null only for a return with no traceable receipt.</summary>
    public Guid? SourceGoodsReceiptId { get; private set; }

    public Guid? PurchaseOrderId { get; private set; }

    /// <summary>The inspection that rejected the material, when the return follows one (spec §6.8).</summary>
    public Guid? QualityInspectionId { get; private set; }

    public SupplierReturnReason Reason { get; private set; }

    public SupplierReturnStatus Status { get; private set; } = SupplierReturnStatus.Draft;

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? CompletedByUserId { get; private set; }

    /// <summary>Carrier/RMA/debit-note paperwork reference for the outbound shipment.</summary>
    public string? ReferenceNumber { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<SupplierReturnLine> _lines = [];

    public IReadOnlyCollection<SupplierReturnLine> Lines => _lines.AsReadOnly();

    private SupplierReturn()
    {
    }

    public static SupplierReturn Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
        Guid warehouseId,
        SupplierReturnReason reason,
        Guid? sourceGoodsReceiptId = null,
        Guid? purchaseOrderId = null,
        Guid? qualityInspectionId = null,
        string? referenceNumber = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var supplierReturn = new SupplierReturn
        {
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Reason = reason,
            SourceGoodsReceiptId = sourceGoodsReceiptId,
            PurchaseOrderId = purchaseOrderId,
            QualityInspectionId = qualityInspectionId,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = SupplierReturnStatus.Draft,
        };

        var number = numberFactory(supplierReturn.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Supplier return number is required.", nameof(numberFactory));

        supplierReturn.Number = number.Trim();

        return supplierReturn;
    }

    public SupplierReturnLine AddLine(
        Guid itemId,
        decimal quantity,
        StockStatus fromStatus,
        Guid? stockLotId = null,
        string? lotNumber = null,
        Guid? stockSerialId = null,
        Guid? locationId = null,
        decimal? unitCost = null,
        string? conditionNote = null)
    {
        if (Status != SupplierReturnStatus.Draft)
            throw new InvalidOperationException($"Cannot add lines to a supplier return in {Status} status.");

        var line = SupplierReturnLine.Create(
            itemId, quantity, fromStatus, stockLotId, lotNumber, stockSerialId, locationId, unitCost, conditionNote);

        _lines.Add(line);

        return line;
    }

    public decimal TotalQuantity => _lines.Sum(l => l.Quantity);

    /// <summary>Null when no line carries a cost — a return without pricing has no value to report.</summary>
    public decimal? TotalValue =>
        _lines.Any(l => l.UnitCost.HasValue)
            ? _lines.Sum(l => (l.UnitCost ?? 0m) * l.Quantity)
            : null;

    /// <summary>
    /// Completes the return and raises <see cref="SupplierReturnCompletedDomainEvent"/>. The command
    /// posts the outbound ledger entries; this closes the record and announces it in the same
    /// transaction as the movement.
    /// </summary>
    public void Complete(Guid completedByUserId, DateTimeOffset completedAt)
    {
        if (Status != SupplierReturnStatus.Draft)
            throw new InvalidOperationException($"Cannot complete a supplier return in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A supplier return needs at least one line.");

        Status = SupplierReturnStatus.Completed;
        CompletedByUserId = completedByUserId;
        CompletedAt = completedAt;

        AddDomainEvent(new SupplierReturnCompletedDomainEvent(
            Id, Number, SupplierId, SourceGoodsReceiptId, PurchaseOrderId, TotalQuantity, TotalValue));
    }

    /// <summary>
    /// Cancels a return that never shipped. A completed return is not cancellable — the stock has
    /// physically left, so correcting it means receiving it back, not erasing the record.
    /// </summary>
    public void Cancel()
    {
        if (Status != SupplierReturnStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel a supplier return in {Status} status.");

        Status = SupplierReturnStatus.Cancelled;
    }
}

/// <summary>One returned batch (spec §6.9).</summary>
public sealed class SupplierReturnLine : AuditableEntity
{
    public Guid SupplierReturnId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>
    /// The status bucket this quantity leaves from. Rejected material returns out of
    /// <see cref="StockStatus.Rejected"/> or <see cref="StockStatus.Quarantine"/>, not out of
    /// Available — posting it against the wrong bucket would leave the real one stranded.
    /// </summary>
    public StockStatus FromStatus { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public Guid? StockSerialId { get; private set; }

    public Guid? LocationId { get; private set; }

    public decimal? UnitCost { get; private set; }

    public string? ConditionNote { get; private set; }

    private SupplierReturnLine()
    {
    }

    internal static SupplierReturnLine Create(
        Guid itemId,
        decimal quantity,
        StockStatus fromStatus,
        Guid? stockLotId,
        string? lotNumber,
        Guid? stockSerialId,
        Guid? locationId,
        decimal? unitCost,
        string? conditionNote)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be positive.");

        if (unitCost is < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        return new SupplierReturnLine
        {
            ItemId = itemId,
            Quantity = quantity,
            FromStatus = fromStatus,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            StockSerialId = stockSerialId,
            LocationId = locationId,
            UnitCost = unitCost,
            ConditionNote = string.IsNullOrWhiteSpace(conditionNote) ? null : conditionNote.Trim(),
        };
    }
}
