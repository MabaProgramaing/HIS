using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class PurchaseOrder : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public PurchaseOrderStatus Status { get; private set; }

    private readonly List<PurchaseOrderLine> _lines = [];

    public IReadOnlyCollection<PurchaseOrderLine> Lines => _lines.AsReadOnly();

    private PurchaseOrder()
    {
    }

    public static PurchaseOrder Create(string number, Guid supplierId, Guid warehouseId)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Purchase order number is required.", nameof(number));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        return new PurchaseOrder
        {
            Number = number.Trim(),
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Status = PurchaseOrderStatus.Draft
        };
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, instead of the caller minting a second, separately-random value that risks
    /// colliding with another one created around the same time.
    /// </summary>
    public static PurchaseOrder Create(Func<Guid, string> numberFactory, Guid supplierId, Guid warehouseId)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var purchaseOrder = new PurchaseOrder
        {
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Status = PurchaseOrderStatus.Draft
        };

        var number = numberFactory(purchaseOrder.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Purchase order number is required.", nameof(numberFactory));

        purchaseOrder.Number = number.Trim();

        return purchaseOrder;
    }

    public void AddLine(Guid itemId, decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be added while the purchase order is in Draft status.");

        _lines.Add(PurchaseOrderLine.Create(itemId, orderedQuantity, bonusQuantity, unitCost));
    }

    /// <summary>
    /// Updates the header (supplier/warehouse) of a Draft purchase order. Both fields are considered
    /// fully mutable while the order remains a draft -- nothing downstream (no lines, no receipts)
    /// has committed against them yet, so there's no consistency risk in changing either.
    /// </summary>
    public void UpdateHeader(Guid supplierId, Guid warehouseId)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("The purchase order can only be edited while in Draft status.");

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        SupplierId = supplierId;
        WarehouseId = warehouseId;
    }

    /// <summary>Updates an existing line's quantity/bonus/cost. Only permitted while the order is Draft.</summary>
    public void UpdateLine(Guid lineId, decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be edited while the purchase order is in Draft status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

        line.Update(orderedQuantity, bonusQuantity, unitCost);
    }

    /// <summary>Removes an existing line. Only permitted while the order is Draft.</summary>
    public void RemoveLine(Guid lineId)
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException("Lines can only be removed while the purchase order is in Draft status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

        _lines.Remove(line);
    }

    public void Submit()
    {
        if (Status != PurchaseOrderStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a purchase order in {Status} status.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot submit a purchase order with no lines.");

        Status = PurchaseOrderStatus.Submitted;
        AddDomainEvent(new PurchaseOrderSubmittedDomainEvent(Id, Number, SupplierId, WarehouseId));
    }

    public void Approve()
    {
        if (Status != PurchaseOrderStatus.Submitted)
            throw new InvalidOperationException($"Cannot approve a purchase order in {Status} status.");

        Status = PurchaseOrderStatus.Approved;
        AddDomainEvent(new PurchaseOrderApprovedDomainEvent(Id, Number, SupplierId, WarehouseId));
    }

    public void Cancel()
    {
        if (Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a purchase order in {Status} status.");

        Status = PurchaseOrderStatus.Cancelled;
    }

    /// <summary>Called by GoodsReceipt confirmation to record what was received against each line and advance status.</summary>
    public void RecordReceipt(Guid lineId, decimal quantity)
    {
        if (Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
            throw new InvalidOperationException($"Cannot receive against a purchase order in {Status} status.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException($"Line '{lineId}' does not belong to this purchase order.");

        line.RecordReceipt(quantity);

        Status = _lines.All(l => l.IsFullyReceived)
            ? PurchaseOrderStatus.Received
            : PurchaseOrderStatus.PartiallyReceived;
    }
}
