using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// Values a ledger row and keeps the <see cref="ItemCostState"/> running average in step with it
/// (spec §25). Sibling of <see cref="StockBalanceProjector"/> and called the same way: after the
/// transaction is appended, inside the same database transaction, so the cost state can never
/// disagree with the ledger it was derived from.
///
/// Cost is stamped on the transaction and then never recalculated. That is the §34 requirement --
/// costing uses effective/historical data and must not depend on mutable current values -- and it is
/// why the valuation report can stop describing itself as an approximation.
/// </summary>
public static class InventoryCostProjector
{
    /// <summary>Used only when no base currency has been configured in Billing yet.</summary>
    public const string FallbackCurrency = "ILS";

    /// <summary>
    /// The currency a new cost enters in when nothing more specific is known: the active base
    /// currency configured in Billing, or <see cref="FallbackCurrency"/> before one exists.
    /// </summary>
    public static async Task<string> BaseCurrencyAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var code = await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency && c.IsActive)
            .Select(c => c.Code)
            .FirstOrDefaultAsync(cancellationToken);

        return code ?? FallbackCurrency;
    }

    /// <summary>
    /// The currency stock is already costed in at a warehouse. Moving stock carries its cost, so a
    /// transfer must land in the sender's currency rather than whatever the base happens to be.
    /// </summary>
    public static async Task<string> CurrencyOfAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var code = await dbContext.ItemCostStates.AsNoTracking()
            .Where(c => c.ItemId == itemId && c.WarehouseId == warehouseId)
            .Select(c => c.CurrencyCode)
            .FirstOrDefaultAsync(cancellationToken);

        return code ?? await BaseCurrencyAsync(dbContext, cancellationToken);
    }

    /// <summary>
    /// Costs an inbound movement at a known purchase price: recomputes the weighted average and
    /// stamps the price paid on the row. Use this only where money actually changed hands (a goods
    /// receipt); everything else flows through <see cref="ApplyAsync"/>.
    /// </summary>
    public static async Task ReceiveAsync(
        IApplicationDbContext dbContext,
        InventoryTransaction tx,
        decimal unitCost,
        string currencyCode,
        CancellationToken cancellationToken,
        Guid? goodsReceiptLineId = null)
    {
        var state = await GetOrCreateAsync(dbContext, tx.ItemId, tx.WarehouseId, currencyCode, cancellationToken);
        state.ReceiveAt(tx.Quantity, unitCost, tx.Type, tx.ReasonCode);

        // A layer is written on every receipt regardless of the method in force. Recording it costs
        // one row; not recording it means a hospital that switches to FIFO next year has no history
        // to switch to, and the first months would price against nothing.
        InventoryFifoCosting.AddLayer(dbContext, tx, unitCost, currencyCode, tx.CreatedAt, goodsReceiptLineId);

        tx.ApplyCost(unitCost, CostMethod.ReceiptCost);
    }

    /// <summary>
    /// Costs any other movement at the average in force right now (spec §25.2: returns, disposal and
    /// adjustments are valued at the average when they post).
    ///
    /// Does nothing when the item has never been received at a recorded cost -- there is no honest
    /// number to use, and inventing a zero would make the valuation report lie in the one direction
    /// nobody would notice. The row keeps a null cost, which reads as "not known".
    ///
    /// A status move is skipped outright: quarantining stock does not change what it cost.
    /// </summary>
    public static async Task ApplyAsync(
        IApplicationDbContext dbContext, InventoryTransaction tx, CancellationToken cancellationToken,
        decimal? costOverride = null)
    {
        if (InventoryTransaction.IsStatusMove(tx.Type))
            return;

        var state = await dbContext.ItemCostStates
            .FirstOrDefaultAsync(c => c.ItemId == tx.ItemId && c.WarehouseId == tx.WarehouseId, cancellationToken);

        if (state is null || state.AverageUnitCost <= 0)
            return;

        // An internal transfer moves the cost with the stock rather than creating any (spec §25.2):
        // the outbound leg relieves the source warehouse at its average, and the inbound leg absorbs
        // that same figure into the destination. No purchase cost is created on either side.
        if (InventoryTransaction.IsInbound(tx.Type))
        {
            tx.ApplyCost(state.AbsorbAt(tx.Quantity, state.AverageUnitCost, tx.Type, tx.ReasonCode), CostMethod.WeightedAverage);
            return;
        }

        // Outbound: the method decides the price. FIFO takes it from the oldest remaining layers;
        // anything else, including FIFO with too little layer history to cover the movement, falls
        // back to the average. Falling back is deliberate -- inventing a price would be the hardest
        // kind of costing error to notice later.
        var method = await InventoryFifoCosting.ResolveMethodAsync(
            dbContext, tx.ItemId, tx.WarehouseId, cancellationToken);

        decimal? fifoCost = method == CostMethod.Fifo
            ? await InventoryFifoCosting.ConsumeAsync(
                dbContext, tx.ItemId, tx.WarehouseId, tx.Quantity, cancellationToken)
            : null;

        // A caller that knows exactly what the stock cost -- a voided receipt takes back what that
        // receipt added -- names the price. FIFO layers are still consumed above so the layer
        // history stays in step; only the value the movement is stamped and relieved at changes.
        var unitCost = costOverride is { } known
            ? state.IssueAt(tx.Quantity, known, tx.Type, tx.ReasonCode)
            : fifoCost is { } fifo
                ? state.IssueAt(tx.Quantity, fifo, tx.Type, tx.ReasonCode)
                : state.IssueAt(tx.Quantity, tx.Type, tx.ReasonCode);

        tx.ApplyCost(
            unitCost,
            costOverride is not null ? CostMethod.ReceiptCost : fifoCost is null ? CostMethod.WeightedAverage : CostMethod.Fifo);
    }

    /// <summary>
    /// Absorbs quantity into a warehouse at a cost carried over from somewhere else -- the receiving
    /// leg of an inter-warehouse transfer, where the destination has its own average but the arriving
    /// stock must keep the cost it left with.
    /// </summary>
    public static async Task AbsorbAsync(
        IApplicationDbContext dbContext,
        InventoryTransaction tx,
        decimal unitCost,
        string currencyCode,
        CancellationToken cancellationToken)
    {
        if (unitCost <= 0)
            return;

        var state = await GetOrCreateAsync(dbContext, tx.ItemId, tx.WarehouseId, currencyCode, cancellationToken);
        state.AbsorbAt(tx.Quantity, unitCost, tx.Type, tx.ReasonCode);
        tx.ApplyCost(unitCost, CostMethod.WeightedAverage);
    }

    /// <summary>Current average for an item in a warehouse, or null when it has never been costed.</summary>
    public static async Task<decimal?> GetAverageAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var state = await dbContext.ItemCostStates.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ItemId == itemId && c.WarehouseId == warehouseId, cancellationToken);

        return state is null || state.AverageUnitCost <= 0 ? null : state.AverageUnitCost;
    }

    private static async Task<ItemCostState> GetOrCreateAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, string currencyCode, CancellationToken cancellationToken)
    {
        var state = await dbContext.ItemCostStates
            .FirstOrDefaultAsync(c => c.ItemId == itemId && c.WarehouseId == warehouseId, cancellationToken);

        if (state is not null)
            return state;

        state = ItemCostState.Create(itemId, warehouseId, currencyCode);
        dbContext.ItemCostStates.Add(state);
        return state;
    }
}
