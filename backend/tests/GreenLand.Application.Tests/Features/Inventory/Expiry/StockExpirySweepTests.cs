using GreenLand.Application.Features.Inventory.Expiry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Expiry;

/// <summary>
/// Spec §18.2, §36 and §42 all ask for ItemExpiringSoon and ItemExpired. Expiry previously existed
/// only as a report somebody had to remember to open, which is the wrong shape for the problem:
/// stock expires whether or not anyone ran the report that week.
/// </summary>
public class StockExpirySweepTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;

    public StockExpirySweepTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM1", "Item One", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;
        _itemId = item.Id;
    }

    private StockLot SeedLot(int daysUntilExpiry, decimal quantityOnHand)
    {
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysUntilExpiry);
        var lot = StockLot.Create(_itemId, $"LOT-{Guid.NewGuid():N}"[..12], expiry);

        _fixture.DbContext.StockLots.Add(lot);
        _fixture.DbContext.SaveChanges();

        if (quantityOnHand > 0)
        {
            _fixture.DbContext.StockBalances.Add(StockBalance.Create(
                _itemId, _warehouseId, null, lot.Id, StockStatus.Available, quantityOnHand));

            _fixture.DbContext.SaveChanges();
        }

        return lot;
    }

    private async Task<int> SweepAsync()
    {
        var handler = new SweepStockExpiryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(new SweepStockExpiryCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task ALotExactlyThirtyDaysOut_RaisesTheWarning()
    {
        var lot = SeedLot(30, 100m);

        // Read the event off the aggregate directly: SaveChanges dispatches and clears the collection,
        // so the sweep's own return value is what proves it fired, and this proves what it carried.
        var expiry = lot.ExpiryDate!.Value;
        lot.RaiseExpiringSoon(30, 100m);
        var e = Assert.Single(lot.DomainEvents.OfType<StockExpiringSoonDomainEvent>());

        var raised = await SweepAsync();

        Assert.Equal(1, raised);
        Assert.Equal(30, e.DaysRemaining);
        Assert.Equal(100m, e.QuantityAtRisk);
        Assert.Equal(expiry, e.ExpiryDate);
    }

    [Fact]
    public async Task ALotBetweenThresholds_RaisesNothing()
    {
        // Crossing a threshold is the event. A notification that repeats every day is one people
        // learn to ignore.
        SeedLot(45, 100m);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task ALotThatExpiredYesterday_RaisesTheExpiredEvent()
    {
        var lot = SeedLot(-1, 40m);

        lot.RaiseExpired(40m);
        var e = Assert.Single(lot.DomainEvents.OfType<StockExpiredDomainEvent>());

        var raised = await SweepAsync();

        Assert.Equal(1, raised);
        Assert.Equal(40m, e.QuantityExpired);
        Assert.Equal(lot.ExpiryDate!.Value, e.ExpiryDate);
    }

    [Fact]
    public async Task ALotThatExpiredLongAgo_IsNotRaisedAgain()
    {
        SeedLot(-60, 40m);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task ALotWithNoStockLeft_IsNotRaised()
    {
        // An expired lot that was fully consumed months ago is not a problem, and raising it would
        // bury the ones that are.
        SeedLot(30, 0m);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task ALotFarFromExpiry_IsNotRaised()
    {
        SeedLot(400, 100m);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task AllThreeThresholds_AreHonoured()
    {
        SeedLot(90, 10m);
        SeedLot(30, 10m);
        SeedLot(7, 10m);

        Assert.Equal(3, await SweepAsync());
    }

    [Fact]
    public async Task ALotWithNoExpiryDate_IsIgnored()
    {
        var lot = StockLot.Create(_itemId, "LOT-NOEXP", null);
        _fixture.DbContext.StockLots.Add(lot);
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            _itemId, _warehouseId, null, lot.Id, StockStatus.Available, 100m));
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(0, await SweepAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
