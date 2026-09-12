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

    /// <summary>
    /// The contract this line's price was checked against (spec §27.3). Null when no contract applied
    /// -- either the supplier has none in force for this item, or the PO predates contract pricing.
    /// </summary>
    public Guid? SupplierContractId { get; private set; }

    /// <summary>The price the contract said, recorded as at the moment the check ran.</summary>
    public decimal? ContractPrice { get; private set; }

    /// <summary>
    /// How far <see cref="UnitCost"/> departs from <see cref="ContractPrice"/>, as a percentage of
    /// the contract price. Positive means the PO is paying over the contract.
    /// </summary>
    public decimal? PriceVariancePercent { get; private set; }

    /// <summary>
    /// True when the variance exceeded the tolerance and somebody should look at it (spec §27.3).
    /// A flag, not a block: a buyer may have a legitimate reason -- an urgent order outside contract
    /// terms, say -- and refusing the PO outright would only push them to work around the system.
    /// </summary>
    public bool HasPriceVariance { get; private set; }

    /// <summary>Quantity received but rejected at inspection (spec §6.5); recorded by P55's quality flow.</summary>
    public decimal RejectedQuantity { get; private set; }

    /// <summary>Quantity sent back to the supplier after receipt (spec §6.5); recorded by P55's return flow.</summary>
    public decimal ReturnedQuantity { get; private set; }

    /// <summary>
    /// What this line is worth before order-level tax and discount, mirroring
    /// <see cref="SupplierQuotationLine.LineTotal"/>. Bonus quantity is free of charge by
    /// definition, so it is deliberately not priced here.
    /// </summary>
    public decimal LineTotal => OrderedQuantity * (UnitCost ?? 0m);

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

    /// <summary>
    /// Records the outcome of pricing this line against a supplier contract (spec §27.3). Stores the
    /// contract price as at the check rather than a pointer to be re-read later: the contract can be
    /// repriced tomorrow, and this line has to keep explaining the decision that was actually made.
    /// </summary>
    internal void RecordContractPriceCheck(
        Guid contractId, decimal contractPrice, decimal tolerancePercent)
    {
        SupplierContractId = contractId;
        ContractPrice = contractPrice;

        if (UnitCost is not { } unitCost || contractPrice <= 0)
        {
            // Nothing to compare. The contract reference is still worth keeping -- it records that
            // the line was priced under an agreement even where no cost was entered.
            PriceVariancePercent = null;
            HasPriceVariance = false;
            return;
        }

        PriceVariancePercent = Math.Round((unitCost - contractPrice) / contractPrice * 100m, 4);
        HasPriceVariance = Math.Abs(PriceVariancePercent.Value) > tolerancePercent;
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

    /// <param name="receivableCeiling">
    /// The most this line may accept in total, from the receipt tolerance in force. Null keeps the
    /// strict behaviour -- ordered plus bonus and not one unit more -- which is what applies when
    /// nobody has configured a tolerance.
    /// </param>
    internal void RecordReceipt(decimal quantity, decimal? receivableCeiling = null)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        // Never below the strict ceiling: a tolerance is permission to accept more than was ordered,
        // never licence to accept less than the line already allows.
        var ceiling = Math.Max(MaxReceivableQuantity, receivableCeiling ?? MaxReceivableQuantity);

        if (ReceivedQuantity + quantity > ceiling)
        {
            throw new InvalidOperationException(
                $"Cannot receive {quantity} against a line that will accept only {ceiling - ReceivedQuantity} more.");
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
