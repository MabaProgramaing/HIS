using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A materialized balance projection (spec §35 StockBalance) keyed by
/// (item, warehouse, location?, lot?, status). Kept in sync transactionally by every ledger post
/// for fast availability/overview queries at scale (spec §39) — it is NOT the source of truth. The
/// InventoryTransaction ledger remains authoritative; <c>RebuildStockBalanceCommand</c>
/// reconstructs this table from the ledger for reconciliation (spec §2 "balances must be
/// reconstructable from the ledger").
/// </summary>
public sealed class StockBalance : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public StockStatus StockStatus { get; private set; }

    public decimal QuantityOnHand { get; private set; }

    private StockBalance()
    {
    }

    public static StockBalance Create(
        Guid itemId, Guid warehouseId, Guid? locationId, Guid? stockLotId, StockStatus stockStatus, decimal quantityOnHand)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        return new StockBalance
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            StockLotId = stockLotId,
            StockStatus = stockStatus,
            QuantityOnHand = quantityOnHand,
        };
    }

    /// <summary>
    /// Applies a signed movement to this bucket, refusing to take it below zero (spec §34: "stock
    /// cannot go negative").
    ///
    /// Twelve handlers check availability before posting, so in practice this never fires -- which is
    /// exactly why it is worth having. Availability checks live in application code and one new caller
    /// that forgets one would breach a core invariant silently, leaving a negative balance that every
    /// downstream report quietly believes. Enforcing it here means the invariant survives callers
    /// nobody has written yet.
    /// </summary>
    public void Adjust(decimal delta)
    {
        var result = QuantityOnHand + delta;

        if (result < 0)
        {
            throw new InvalidOperationException(
                $"This movement would take stock to {result}, and stock cannot go negative. "
                + "Check availability before posting, or post a positive adjustment first if the "
                + "physical count genuinely differs from the ledger.");
        }

        QuantityOnHand = result;
    }

    /// <summary>
    /// Overwrites the quantity outright. Used only by the ledger rebuild, which recomputes this
    /// projection from the authoritative transactions -- it is not subject to the movement guard
    /// above because it is not a movement: it is the ledger's own arithmetic being restated.
    /// </summary>
    public void SetQuantity(decimal quantity) => QuantityOnHand = quantity;
}
