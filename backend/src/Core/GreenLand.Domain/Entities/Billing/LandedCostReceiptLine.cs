using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// One received batch (a goods receipt line) that a <see cref="LandedCostAllocation"/> spreads its
/// inventory-cost charges over, with the measures the allocation bases need.
///
/// Weight and volume are captured here, per shipment, rather than read from the item: freight is charged
/// on what was actually shipped -- packaging, pallets and all, as printed on the bill of lading -- not on a
/// catalogue figure, and the item master has no such figures anyway. Quantity and supplier unit cost are a
/// snapshot of the receipt line, so the allocation keeps explaining itself if anything about the receipt is
/// later read differently.
/// </summary>
public sealed class LandedCostReceiptLine : AuditableEntity
{
    public Guid LandedCostAllocationId { get; private set; }

    public Guid GoodsReceiptId { get; private set; }

    public Guid GoodsReceiptLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>The supplier's unit price as received -- the cost the landed cost is added to.</summary>
    public decimal UnitCost { get; private set; }

    /// <summary>Shipped weight of this batch, in kilograms.</summary>
    public decimal? WeightKg { get; private set; }

    /// <summary>Shipped volume of this batch, in cubic metres.</summary>
    public decimal? VolumeCubicMetres { get; private set; }

    /// <summary>This line's relative share under <see cref="LandedCostAllocationBasis.Custom"/>.</summary>
    public decimal? CustomFactor { get; private set; }

    /// <summary>The inventory-cost charges allocated to this line. Zero until posted.</summary>
    public decimal AllocatedAmount { get; private set; }

    /// <summary>
    /// The part of <see cref="AllocatedAmount"/> that went into the value of stock still on hand. The rest
    /// belonged to units already issued before the charge was known, and was posted to consumption instead:
    /// raising the value of stock that has gone would leave value on the books with nothing behind it.
    /// </summary>
    public decimal CapitalizedAmount { get; private set; }

    public decimal ReceiptValue => Math.Round(Quantity * UnitCost, 4);

    public decimal ConsumedAmount => AllocatedAmount - CapitalizedAmount;

    private LandedCostReceiptLine()
    {
    }

    internal static LandedCostReceiptLine Create(
        Guid allocationId,
        Guid goodsReceiptId,
        Guid goodsReceiptLineId,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        decimal unitCost,
        decimal? weightKg,
        decimal? volumeCubicMetres,
        decimal? customFactor)
    {
        if (goodsReceiptId == Guid.Empty || goodsReceiptLineId == Guid.Empty || itemId == Guid.Empty || warehouseId == Guid.Empty)
            throw new ArgumentException("Goods receipt, receipt line, item and warehouse are required.", nameof(goodsReceiptLineId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A received quantity must be positive.");

        if (unitCost < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "A unit cost cannot be negative.");

        if (weightKg is < 0 || volumeCubicMetres is < 0 || customFactor is < 0)
            throw new ArgumentOutOfRangeException(nameof(weightKg), "Weight, volume and custom factor cannot be negative.");

        return new LandedCostReceiptLine
        {
            LandedCostAllocationId = allocationId,
            GoodsReceiptId = goodsReceiptId,
            GoodsReceiptLineId = goodsReceiptLineId,
            ItemId = itemId,
            WarehouseId = warehouseId,
            Quantity = quantity,
            UnitCost = unitCost,
            WeightKg = weightKg,
            VolumeCubicMetres = volumeCubicMetres,
            CustomFactor = customFactor,
        };
    }

    /// <summary>This line's measure under a basis, or null when the measure was never captured.</summary>
    public decimal? MeasureFor(LandedCostAllocationBasis basis) => basis switch
    {
        LandedCostAllocationBasis.Quantity => Quantity,
        LandedCostAllocationBasis.Value => ReceiptValue,
        LandedCostAllocationBasis.Weight => WeightKg,
        LandedCostAllocationBasis.Volume => VolumeCubicMetres,
        LandedCostAllocationBasis.Custom => CustomFactor,
        _ => throw new ArgumentOutOfRangeException(nameof(basis)),
    };

    internal void RecordPosting(decimal allocatedAmount, decimal capitalizedAmount)
    {
        if (capitalizedAmount < 0 || capitalizedAmount > allocatedAmount)
            throw new ArgumentOutOfRangeException(nameof(capitalizedAmount), "The capitalised part must lie between zero and the amount allocated.");

        AllocatedAmount = allocatedAmount;
        CapitalizedAmount = capitalizedAmount;
    }
}
