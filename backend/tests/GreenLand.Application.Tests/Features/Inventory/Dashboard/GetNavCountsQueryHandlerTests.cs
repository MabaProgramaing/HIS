using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetNavCounts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Dashboard;

/// <summary>
/// The sidebar counts. Each is a status count meant to equal what the matching list shows with its
/// queue filter; the two derived ones -- low stock and expiring lots -- read the balance projection,
/// and the test for them is that the projection-based answer equals the rule the reports apply.
/// </summary>
public class GetNavCountsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly NavCountsCache _cache = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public GetNavCountsQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id, minQuantity: 5m, lotTrackingRequired: true, expiryTrackingRequired: true);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetNavCountsQueryHandler Handler() => new(_fixture.DbContext, _clock, _cache);

    private async Task ReceiveLotAsync(string lot, DateOnly expiry, decimal quantity)
    {
        var stockLot = StockLot.Create(_itemId, lot, expiry);
        _fixture.DbContext.StockLots.Add(stockLot);
        await _fixture.DbContext.SaveChangesAsync();

        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity,
            lotNumber: lot, expiryDate: expiry, stockLotId: stockLot.Id, stockStatus: StockStatus.Available);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task AnEmptyModule_CountsNothingButTheUnstockedThresholdItem()
    {
        var result = await Handler().Handle(new GetNavCountsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.ReceiptsAwaitingInspection);
        Assert.Equal(0, result.Value.ExpiringLots);

        // An item with a minimum and no stock anywhere is short at every warehouse -- the same
        // answer the Warehouse Shortages report gives.
        Assert.Equal(1, result.Value.LowStockScopes);
    }

    [Fact]
    public async Task ExpiringLots_CountsLotsInsideTheWindowThatStillHaveStock()
    {
        var today = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);

        await ReceiveLotAsync("SOON", today.AddDays(30), 10m);
        await ReceiveLotAsync("LATER", today.AddDays(400), 10m);

        var result = await Handler().Handle(new GetNavCountsQuery(), CancellationToken.None);

        Assert.Equal(1, result.Value.ExpiringLots);
        // 20 on hand against a minimum of 5: no longer short.
        Assert.Equal(0, result.Value.LowStockScopes);
    }

    /// <summary>
    /// The sidebar asks every minute from every page; the answer is held for thirty seconds so that
    /// costs one query per facility per half-minute regardless of how many people are looking.
    /// </summary>
    [Fact]
    public async Task ASecondAskWithinTheWindow_IsAnsweredFromTheCache()
    {
        var first = await Handler().Handle(new GetNavCountsQuery(), CancellationToken.None);

        var today = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);
        await ReceiveLotAsync("SOON", today.AddDays(30), 10m);

        var second = await Handler().Handle(new GetNavCountsQuery(), CancellationToken.None);

        Assert.Same(first.Value, second.Value);
        Assert.Equal(0, second.Value.ExpiringLots);
    }

    public void Dispose() => _fixture.Dispose();
}
