using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Costing;

/// <summary>
/// First-in-first-out costing, which the enum has claimed to support since costing was built and
/// which was never once assigned: there was nowhere to record that the first batch cost one price
/// and the second another, because a running average forgets that by construction.
///
/// The decisive test is the one where FIFO and weighted average give different answers. A test that
/// only proved "a cost came back" would have passed throughout the years FIFO did not exist.
///
/// Runs on Postgres because FIFO sorts layers by their DateTimeOffset arrival time, and SQLite
/// cannot ORDER BY that at all -- see SqliteDateTimeOffsetProbeTests. Ordering client-side instead
/// would mean loading every layer for the item to price one issue.
/// </summary>
public class FifoCostingTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _categoryId;

    public FifoCostingTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void UseFifo() => Policy(CostMethod.Fifo);

    private void Policy(CostMethod method, Guid? categoryId = null)
    {
        _fixture.DbContext.InventoryCostingPolicies.Add(
            InventoryCostingPolicy.Create(method, categoryId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Receives at a stated price, laying down a cost layer.</summary>
    private async Task ReceiveAsync(decimal quantity, decimal unitCost, DateTimeOffset receivedAt)
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await InventoryCostProjector.ReceiveAsync(_fixture.DbContext, tx, unitCost, "JOD", CancellationToken.None);

        // The layer's age is what FIFO sorts on, and CreatedAt is stamped by the audit interceptor.
        await _fixture.DbContext.SaveChangesAsync();

        var layer = await _fixture.DbContext.InventoryCostLayers
            .OrderByDescending(l => l.CreatedAt).FirstAsync(l => l.UnitCost == unitCost);

        _fixture.DbContext.Entry(layer).Property(nameof(InventoryCostLayer.ReceivedAt)).CurrentValue = receivedAt;
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<InventoryTransaction> IssueAsync(decimal quantity)
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return tx;
    }

    /// <summary>
    /// The whole point. Two receipts at different prices: FIFO prices the issue at the older one,
    /// while the weighted average would say 2.20. If these ever agree, FIFO is not happening.
    /// </summary>
    [RequiresPostgresFact]
    public async Task Issue_UnderFifo_IsPricedAtTheOldestLayerNotTheAverage()
    {
        UseFifo();

        await ReceiveAsync(100m, 2.00m, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await ReceiveAsync(100m, 2.40m, new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

        var issue = await IssueAsync(50m);

        Assert.Equal(2.00m, issue.UnitCost);
        Assert.Equal(CostMethod.Fifo, issue.CostMethod);
    }

    [RequiresPostgresFact]
    public async Task Issue_SpanningTwoLayers_BlendsThemInProportion()
    {
        UseFifo();

        await ReceiveAsync(100m, 2.00m, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await ReceiveAsync(100m, 2.40m, new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

        // 100 at 2.00 then 50 at 2.40 = 320.00 over 150 units.
        var issue = await IssueAsync(150m);

        Assert.Equal(2.133333m, issue.UnitCost);
    }

    [RequiresPostgresFact]
    public async Task Issue_WithNoPolicy_StillUsesTheWeightedAverage()
    {
        await ReceiveAsync(100m, 2.00m, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await ReceiveAsync(100m, 2.40m, new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

        var issue = await IssueAsync(50m);

        Assert.Equal(2.20m, issue.UnitCost);
        Assert.Equal(CostMethod.WeightedAverage, issue.CostMethod);
    }

    /// <summary>
    /// Stock that predates FIFO being switched on has no layers to price against. Falling back to the
    /// average is the honest answer; inventing a price would be the hardest costing error to spot.
    /// </summary>
    [RequiresPostgresFact]
    public async Task Issue_UnderFifoWithInsufficientLayers_FallsBackToTheAverage()
    {
        UseFifo();

        await ReceiveAsync(100m, 2.00m, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        // Stock on the shelf whose layers were never recorded -- exactly what a hospital has on the
        // day it switches costing to FIFO. The balance is real; the layer history is not there yet.
        _fixture.DbContext.InventoryCostLayers.RemoveRange(
            await _fixture.DbContext.InventoryCostLayers.ToListAsync());

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var issue = await IssueAsync(50m);

        Assert.Equal(CostMethod.WeightedAverage, issue.CostMethod);
        Assert.Equal(2.00m, issue.UnitCost);
    }

    [RequiresPostgresFact]
    public async Task ResolveMethod_PrefersTheMoreSpecificPolicy()
    {
        Policy(CostMethod.WeightedAverage);
        Policy(CostMethod.Fifo, _categoryId);

        var method = await InventoryFifoCosting.ResolveMethodAsync(
            _fixture.DbContext, _itemId, _warehouseId, CancellationToken.None);

        Assert.Equal(CostMethod.Fifo, method);
    }

    /// <summary>
    /// Layers are written whatever the method in force, so a hospital switching to FIFO next year has
    /// history to switch to rather than months of movements priced against nothing.
    /// </summary>
    [RequiresPostgresFact]
    public async Task Receipt_RecordsALayerEvenWhenCostingOnAverage()
    {
        await ReceiveAsync(20m, 3.00m, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero));

        var layer = Assert.Single(await _fixture.DbContext.InventoryCostLayers.AsNoTracking().ToListAsync());

        Assert.Equal(20m, layer.QuantityRemaining);
        Assert.Equal(3.00m, layer.UnitCost);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
