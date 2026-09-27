namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One received batch against one purchase-order line. A single PO line may be satisfied by several
/// of these when a delivery arrives split across lots with different expiry dates (spec §6.7) —
/// which is why lot/expiry/manufacturing attributes live here on the line rather than on the header.
/// </summary>
public sealed class GoodsReceiptLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid GoodsReceiptId { get; private set; }

    public Guid PurchaseOrderLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Portion of Quantity that is free-of-charge bonus stock rather than against the ordered amount.</summary>
    public decimal? BonusQuantity { get; private set; }

    /// <summary>Actual per-unit cost paid for this receipt, in the item's base UOM. Optional -- not every receipt records cost.</summary>
    public decimal? UnitCost { get; private set; }

    /// <summary>Batch/lot identifier for this row. Required for lot-tracked items (enforced by the handler).</summary>
    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public DateOnly? ManufacturingDate { get; private set; }

    public Guid? ManufacturerId { get; private set; }

    public string? CountryOfOrigin { get; private set; }

    /// <summary>Bin/shelf this batch was put away to, when receiving records a location (spec §6.7).</summary>
    public Guid? LocationId { get; private set; }

    /// <summary>The <see cref="StockLot"/> this row resolved to, once the handler has posted the ledger entry.</summary>
    public Guid? StockLotId { get; private set; }

    /// <summary>
    /// Status the received quantity landed in. Normally
    /// <see cref="StockStatus.PendingInspection"/> under the received-not-available rule (spec
    /// §6.7/§34); recorded here so a later inspection knows what to move out of.
    /// </summary>
    public StockStatus ReceivedIntoStatus { get; private set; } = StockStatus.PendingInspection;

    /// <summary>
    /// Additional purchase cost (freight, customs, insurance...) allocated to each unit of this batch by
    /// posted landed cost allocations (spec §131), accumulated across them. Kept apart from
    /// <see cref="UnitCost"/>, which stays the supplier's price: the three-way match compares the supplier's
    /// invoice against the supplier's price, and would flag every landed shipment as a price variance if the
    /// two were folded together.
    /// </summary>
    public decimal LandedCostPerUnit { get; private set; }

    /// <summary>What a unit of this batch actually cost to get onto the shelf. Null when no price was recorded.</summary>
    public decimal? LandedUnitCost => UnitCost is { } cost ? cost + LandedCostPerUnit : null;

    private GoodsReceiptLine()
    {
    }

    internal static GoodsReceiptLine Create(
        Guid purchaseOrderLineId,
        Guid itemId,
        decimal quantity,
        decimal? bonusQuantity = null,
        decimal? unitCost = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        DateOnly? manufacturingDate = null,
        Guid? manufacturerId = null,
        string? countryOfOrigin = null,
        Guid? locationId = null,
        StockStatus receivedIntoStatus = StockStatus.PendingInspection)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new ArgumentException("Purchase order line is required.", nameof(purchaseOrderLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        if (bonusQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(bonusQuantity), "Bonus quantity cannot be negative.");

        if (unitCost is < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        if (manufacturingDate is { } mfg && expiryDate is { } exp && mfg > exp)
            throw new ArgumentException("Manufacturing date cannot be after the expiry date.", nameof(manufacturingDate));

        return new GoodsReceiptLine
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            ItemId = itemId,
            Quantity = quantity,
            BonusQuantity = bonusQuantity,
            UnitCost = unitCost,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            ManufacturingDate = manufacturingDate,
            ManufacturerId = manufacturerId,
            CountryOfOrigin = string.IsNullOrWhiteSpace(countryOfOrigin) ? null : countryOfOrigin.Trim(),
            LocationId = locationId,
            ReceivedIntoStatus = receivedIntoStatus,
        };
    }

    /// <summary>Records which stock lot this batch resolved to, once the handler has created or matched it.</summary>
    public void AttachStockLot(Guid? stockLotId) => StockLotId = stockLotId;

    /// <summary>Adds a landed cost allocation's per-unit share to what this batch cost.</summary>
    /// <summary>A landed cost on this batch was reversed.</summary>
    public void RemoveLandedCost(decimal perUnit)
    {
        if (perUnit < 0 || perUnit > LandedCostPerUnit)
            throw new ArgumentOutOfRangeException(nameof(perUnit), "A reversed landed cost must lie between zero and the landed cost the batch carries.");

        LandedCostPerUnit -= perUnit;
    }

    public void ApplyLandedCost(decimal perUnit)
    {
        if (perUnit < 0)
            throw new ArgumentOutOfRangeException(nameof(perUnit), "A landed cost cannot reduce what the goods cost.");

        if (UnitCost is null)
            throw new InvalidOperationException("A batch received without a unit cost has no cost to add landed cost to.");

        LandedCostPerUnit += perUnit;
    }
}
