using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Commands.RebuildStockBalance;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockAvailability;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

/// <summary>
/// Spec §35/§39: the StockBalance projection stays consistent with the authoritative ledger, and
/// the availability breakdown (On Hand / Reserved / Unavailable / Available) is correct.
/// </summary>
public class StockBalanceProjectionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public StockBalanceProjectionTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        _fixture.DbContext.AddRange(category, uom, item, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _itemId = item.Id;
        _warehouseId = warehouse.Id;
    }

    private PostInventoryTransactionCommandHandler PostHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

    private Task Post(InventoryTransactionType type, decimal qty) =>
        PostHandler().Handle(
            new PostInventoryTransactionCommand(type, _itemId, _warehouseId, qty, null, null, null),
            CancellationToken.None);

    [Fact]
    public async Task Projection_MatchesTheLedgerAfterASequenceOfMovements()
    {
        await Post(InventoryTransactionType.OpeningBalance, 100m);
        _fixture.DbContext.ChangeTracker.Clear();
        await Post(InventoryTransactionType.Receipt, 50m);
        _fixture.DbContext.ChangeTracker.Clear();
        await Post(InventoryTransactionType.Issue, 30m);
        _fixture.DbContext.ChangeTracker.Clear();
        await Post(InventoryTransactionType.PositiveAdjustment, 5m);
        _fixture.DbContext.ChangeTracker.Clear();
        await Post(InventoryTransactionType.NegativeAdjustment, 10m);
        _fixture.DbContext.ChangeTracker.Clear();

        var ledgerRows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemId && t.WarehouseId == _warehouseId)
            .Select(t => new { t.Type, t.Quantity })
            .ToListAsync();
        var ledgerBalance = ledgerRows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
        var projectionTotal = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(115m, ledgerBalance);
        Assert.Equal(ledgerBalance, projectionTotal);
    }

    [Fact]
    public async Task RebuildStockBalance_ReproducesTheProjectionExactly()
    {
        await Post(InventoryTransactionType.OpeningBalance, 200m);
        _fixture.DbContext.ChangeTracker.Clear();
        await Post(InventoryTransactionType.Issue, 75m);
        _fixture.DbContext.ChangeTracker.Clear();

        var before = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId).SumAsync(b => b.QuantityOnHand);

        // Corrupt the projection, then rebuild.
        foreach (var row in await _fixture.DbContext.StockBalances.ToListAsync())
            row.SetQuantity(row.QuantityOnHand + 999m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var rebuild = new RebuildStockBalanceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await rebuild.Handle(new RebuildStockBalanceCommand(_itemId, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var after = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId).SumAsync(b => b.QuantityOnHand);
        Assert.Equal(before, after);
        Assert.Equal(125m, after);
    }

    [Fact]
    public async Task GetStockAvailability_ExcludesUnavailableStatusesFromAvailable()
    {
        await Post(InventoryTransactionType.OpeningBalance, 100m);
        _fixture.DbContext.ChangeTracker.Clear();

        // Move 20 into Quarantine — a status swap: outbound from Available, inbound to Quarantine.
        var qOut = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeOut, _itemId, _warehouseId, 20m, stockStatus: StockStatus.Available);
        var qIn = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeIn, _itemId, _warehouseId, 20m, stockStatus: StockStatus.Quarantine);
        _fixture.DbContext.InventoryTransactions.AddRange(qOut, qIn);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, qOut, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, qIn, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetStockAvailabilityQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetStockAvailabilityQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(100m, result.Value.OnHand);
        Assert.Equal(20m, result.Value.Unavailable);
        Assert.Equal(0m, result.Value.Reserved);
        Assert.Equal(80m, result.Value.Available);
    }

    public void Dispose() => _fixture.Dispose();
}
