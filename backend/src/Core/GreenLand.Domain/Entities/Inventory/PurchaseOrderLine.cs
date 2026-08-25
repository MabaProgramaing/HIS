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

    /// <summary>The maximum quantity that can legitimately be received against this line, ordered plus any bonus.</summary>
    public decimal MaxReceivableQuantity => OrderedQuantity + (BonusQuantity ?? 0);

    public decimal RemainingQuantity => MaxReceivableQuantity - ReceivedQuantity;

    public bool IsFullyReceived => ReceivedQuantity >= MaxReceivableQuantity;

    private PurchaseOrderLine()
    {
    }

    internal static PurchaseOrderLine Create(Guid itemId, decimal orderedQuantity, decimal? bonusQuantity = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (orderedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity), "Ordered quantity must be positive.");

        if (bonusQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(bonusQuantity), "Bonus quantity cannot be negative.");

        return new PurchaseOrderLine
        {
            ItemId = itemId,
            OrderedQuantity = orderedQuantity,
            BonusQuantity = bonusQuantity,
            ReceivedQuantity = 0
        };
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
