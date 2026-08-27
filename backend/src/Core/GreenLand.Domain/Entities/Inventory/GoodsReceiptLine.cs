namespace GreenLand.Domain.Entities.Inventory;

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

    private GoodsReceiptLine()
    {
    }

    internal static GoodsReceiptLine Create(
        Guid purchaseOrderLineId, Guid itemId, decimal quantity, decimal? bonusQuantity = null, decimal? unitCost = null)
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

        return new GoodsReceiptLine
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            ItemId = itemId,
            Quantity = quantity,
            BonusQuantity = bonusQuantity,
            UnitCost = unitCost
        };
    }
}
