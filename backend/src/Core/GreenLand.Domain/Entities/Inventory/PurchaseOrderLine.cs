namespace GreenLand.Domain.Entities.Inventory;

public sealed class PurchaseOrderLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid PurchaseOrderId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal OrderedQuantity { get; private set; }

    public decimal ReceivedQuantity { get; private set; }

    /// <summary>Extra free-of-charge quantity the supplier may send on top of OrderedQuantity (e.g. "10 ordered + 1 free").</summary>
    public decimal? BonusQuantity { get; private set; }

    /// <summary>Agreed per-unit cost for this line, in the item's base UOM. Optional -- not every PO records cost.</summary>
    public decimal? UnitCost { get; private set; }

    /// <summary>The maximum quantity that can legitimately be received against this line, ordered plus any bonus.</summary>
    public decimal MaxReceivableQuantity => OrderedQuantity + (BonusQuantity ?? 0);

    public decimal RemainingQuantity => MaxReceivableQuantity - ReceivedQuantity;

    public bool IsFullyReceived => ReceivedQuantity >= MaxReceivableQuantity;

    private PurchaseOrderLine()
    {
    }

    internal static PurchaseOrderLine Create(
        Guid itemId, decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (orderedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity), "Ordered quantity must be positive.");

        if (bonusQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(bonusQuantity), "Bonus quantity cannot be negative.");

        if (unitCost is < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        return new PurchaseOrderLine
        {
            ItemId = itemId,
            OrderedQuantity = orderedQuantity,
            BonusQuantity = bonusQuantity,
            UnitCost = unitCost,
            ReceivedQuantity = 0
        };
    }

    internal void Update(decimal orderedQuantity, decimal? bonusQuantity = null, decimal? unitCost = null)
    {
        if (orderedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity), "Ordered quantity must be positive.");

        if (bonusQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(bonusQuantity), "Bonus quantity cannot be negative.");

        if (unitCost is < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        OrderedQuantity = orderedQuantity;
        BonusQuantity = bonusQuantity;
        UnitCost = unitCost;
    }

    internal void RecordReceipt(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        if (ReceivedQuantity + quantity > MaxReceivableQuantity)
        {
            throw new InvalidOperationException(
                $"Cannot receive {quantity} against a line with only {RemainingQuantity} remaining.");
        }

        ReceivedQuantity += quantity;
    }
}
