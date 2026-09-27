using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The running weighted-average cost of one item in one warehouse (spec §25.1). Exists so an issue
/// can be valued at what the stock actually cost rather than at whatever the most recent purchase
/// order happened to say -- which is what §34 forbids when it requires costing to use "effective/
/// historical data" and "not depend on mutable current values without versioning".
///
/// Costing is per warehouse, not global: the same item bought under different contracts for two
/// facilities genuinely has two different costs, and averaging them would make both wrong.
/// </summary>
public sealed class ItemCostState : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>
    /// Quantity the current average is carried over. This is the costing quantity, which can drift
    /// from <see cref="StockBalance"/> when movements post without a known cost.
    /// </summary>
    public decimal QuantityOnHand { get; private set; }

    /// <summary>Current weighted-average cost per base unit.</summary>
    public decimal AverageUnitCost { get; private set; }

    /// <summary>
    /// Value of the stock this state is carrying. Held rather than recomputed from quantity x average
    /// so rounding does not accumulate away from the ledger.
    /// </summary>
    public decimal TotalValue { get; private set; }

    public string CurrencyCode { get; private set; } = "JOD";

    /// <summary>When the average last moved, so a valuation can state how current it is.</summary>
    public DateTimeOffset LastCostedAt { get; private set; }

    private ItemCostState()
    {
    }

    public static ItemCostState Create(Guid itemId, Guid warehouseId, string currencyCode)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        return new ItemCostState
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? "JOD" : currencyCode.Trim().ToUpperInvariant(),
            QuantityOnHand = 0m,
            AverageUnitCost = 0m,
            TotalValue = 0m,
            LastCostedAt = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>
    /// Folds a receipt into the average (spec §25.2): new average = (existing value + received value)
    /// / (existing quantity + received quantity). Returns the resulting average so the caller can
    /// stamp it on the ledger row.
    ///
    /// Note what this deliberately does not do: it never revalues movements already posted. Stock
    /// bought yesterday at one price stays worth that price after today's purchase at another.
    /// </summary>
    public decimal ReceiveAt(
        decimal quantity, decimal unitCost, InventoryTransactionType? source = null, string? reasonCode = null) =>
        BringIn(quantity, unitCost, InventoryCostDirection.Received, source, reasonCode);

    private decimal BringIn(
        decimal quantity, decimal unitCost, InventoryCostDirection direction,
        InventoryTransactionType? source, string? reasonCode)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        if (unitCost < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        var newQuantity = QuantityOnHand + quantity;
        TotalValue = Math.Round(TotalValue + (quantity * unitCost), 4);
        QuantityOnHand = newQuantity;

        // A receipt onto a negative costing quantity would otherwise produce a nonsense average;
        // the price just paid is the only defensible figure in that case.
        AverageUnitCost = newQuantity > 0 ? Math.Round(TotalValue / newQuantity, 6) : unitCost;

        LastCostedAt = DateTimeOffset.UtcNow;
        RaiseCostPosted(quantity, unitCost, direction, source, reasonCode);
        return AverageUnitCost;
    }

    /// <summary>
    /// Values an outbound movement at the average in force right now and relieves that value from
    /// the state. The average itself does not move -- that is what makes it a weighted average of
    /// purchases rather than of everything that ever happened.
    /// </summary>
    public decimal IssueAt(decimal quantity, InventoryTransactionType? source = null, string? reasonCode = null) =>
        IssueAt(quantity, AverageUnitCost, source, reasonCode);

    /// <summary>
    /// Values an outbound movement at a cost decided elsewhere, and relieves that value.
    ///
    /// Exists for FIFO, where the price comes from the oldest remaining cost layer rather than from
    /// the running average. The average itself is deliberately left where it is: it remains a
    /// weighted average of purchases, and moving it to follow a FIFO issue would make it a weighted
    /// average of nothing in particular.
    /// </summary>
    public decimal IssueAt(
        decimal quantity, decimal unitCost, InventoryTransactionType? source = null, string? reasonCode = null)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Issued quantity must be positive.");

        if (unitCost < 0)
            throw new ArgumentOutOfRangeException(nameof(unitCost), "Unit cost cannot be negative.");

        QuantityOnHand -= quantity;
        TotalValue = Math.Round(Math.Max(0m, TotalValue - (quantity * unitCost)), 4);
        LastCostedAt = DateTimeOffset.UtcNow;
        RaiseCostPosted(quantity, unitCost, InventoryCostDirection.Issued, source, reasonCode);
        return unitCost;
    }

    /// <summary>
    /// Brings quantity back in at a cost established elsewhere -- the receiving leg of an internal
    /// transfer, or a return to store. Spec §25.2: internal transfers preserve cost and do not create
    /// new purchase cost. Arithmetically identical to a receipt, kept separate so a caller cannot
    /// pass a purchase price down this path by accident.
    /// </summary>
    public decimal AbsorbAt(
        decimal quantity, decimal unitCost, InventoryTransactionType? source = null, string? reasonCode = null) =>
        BringIn(quantity, unitCost, InventoryCostDirection.Absorbed, source, reasonCode);

    /// <summary>
    /// Adds value to the stock without adding quantity -- a landed cost arriving after the goods did
    /// (spec §131) -- and moves the average accordingly.
    ///
    /// Deliberately raises no <see cref="InventoryCostPostedDomainEvent"/>: that event is what the
    /// inventory-to-ledger bridge journals as a purchase against Goods-Received-Not-Invoiced, whereas a
    /// landed cost is journalled by its own allocation against whichever accrual its charge belongs to.
    /// Raising it here would book the same value twice.
    /// </summary>
    /// <summary>Takes a reversed landed cost back out of the running value -- never more than the stock is worth.</summary>
    public void RemoveLandedCost(decimal value)
    {
        if (value < 0 || value > TotalValue)
            throw new ArgumentOutOfRangeException(nameof(value), "A reversed landed cost must lie between zero and what the stock is worth.");

        if (value == 0)
            return;

        TotalValue = Math.Round(TotalValue - value, 4);

        if (QuantityOnHand > 0)
            AverageUnitCost = Math.Round(TotalValue / QuantityOnHand, 6);

        LastCostedAt = DateTimeOffset.UtcNow;
    }

    public void Revalue(decimal value)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "A landed cost cannot reduce what the stock is worth.");

        if (value == 0)
            return;

        TotalValue = Math.Round(TotalValue + value, 4);

        if (QuantityOnHand > 0)
            AverageUnitCost = Math.Round(TotalValue / QuantityOnHand, 6);

        LastCostedAt = DateTimeOffset.UtcNow;
    }

    private void RaiseCostPosted(
        decimal quantity, decimal unitCost, InventoryCostDirection direction,
        InventoryTransactionType? source, string? reasonCode) =>
        AddDomainEvent(new InventoryCostPostedDomainEvent(
            ItemId, WarehouseId, quantity, unitCost, AverageUnitCost, CurrencyCode, direction, source, reasonCode));
}
