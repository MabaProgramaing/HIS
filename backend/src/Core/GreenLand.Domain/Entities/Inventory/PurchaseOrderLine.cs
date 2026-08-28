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

    /// <summary>Quantity received but rejected at inspection (spec §6.5); recorded by P55's quality flow.</summary>
    public decimal RejectedQuantity { get; private set; }

    /// <summary>Quantity sent back to the supplier after receipt (spec §6.5); recorded by P55's return flow.</summary>
    public decimal ReturnedQuantity { get; private set; }

    /// <summary>The maximum quantity that can legitimately be received against this line, ordered plus any bonus.</summary>
    public decimal MaxReceivableQuantity => OrderedQuantity + (BonusQuantity ?? 0);

    public decimal RemainingQuantity => MaxReceivableQuantity - ReceivedQuantity;

    /// <summary>
    /// What the supplier still owes (spec §6.5). Rejected and returned quantities were received but
    /// did not stay, so they reopen the line: the order is not settled until they are re-supplied or
    /// the shortfall is explicitly explained at closure (spec §34).
    /// </summary>
    public decimal OpenQuantity => MaxReceivableQuantity - ReceivedQuantity + RejectedQuantity + ReturnedQuantity;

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

    /// <summary>
    /// Undoes a receipt when its goods receipt is voided. Distinct from rejection and return, which
    /// record that something real happened to goods that did arrive; voiding says the receipt should
    /// never have been booked, so the quantity is removed rather than reopened alongside it.
    /// </summary>
    internal void ReverseReceipt(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Reversed quantity must be positive.");

        if (quantity > ReceivedQuantity - RejectedQuantity - ReturnedQuantity)
            throw new InvalidOperationException("Cannot reverse more than the quantity still standing as received on this line.");

        ReceivedQuantity -= quantity;
    }

    /// <summary>Records quantity rejected at inspection, reopening that much of the line (spec §6.5).</summary>
    internal void RecordRejection(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Rejected quantity must be positive.");

        if (RejectedQuantity + quantity > ReceivedQuantity)
            throw new InvalidOperationException("Cannot reject more than has been received on this line.");

        RejectedQuantity += quantity;
    }

    /// <summary>Records quantity returned to the supplier after receipt, reopening that much of the line (spec §6.5).</summary>
    internal void RecordReturn(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Returned quantity must be positive.");

        if (ReturnedQuantity + quantity > ReceivedQuantity)
            throw new InvalidOperationException("Cannot return more than has been received on this line.");

        ReturnedQuantity += quantity;
    }
}
