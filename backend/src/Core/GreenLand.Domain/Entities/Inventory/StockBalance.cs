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

    public void Adjust(decimal delta) => QuantityOnHand += delta;

    public void SetQuantity(decimal quantity) => QuantityOnHand = quantity;
}
