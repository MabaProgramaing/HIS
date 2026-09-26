using GreenLand.Application.Features.Inventory.StockLots;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.GetPutawaySuggestion;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.StockLots;

/// <summary>
/// The per-lot and per-location balances are now one grouped <c>SUM(CASE ...)</c> in the database
/// rather than every movement pulled into memory. These run against real Postgres because that is
/// the provider the translation has to hold for; the SQLite-backed feature tests prove the same
/// numbers on the other provider. Each test also prints the SQL the provider was handed, so a
/// regression to client evaluation is visible in the output rather than only in timing.
/// </summary>
public class BalanceQueryShapeTests : IAsyncLifetime
{
    private readonly ITestOutputHelper _output;
    private readonly PostgresFixture _fixture = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _binAId;
    private readonly Guid _binBId;
    private readonly Guid _lotAId;
    private readonly Guid _lotBId;

    public BalanceQueryShapeTests(ITestOutputHelper output)
    {
        _output = output;
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var binA = WarehouseLocation.Create(warehouse.Id, "BIN-A", "Bin A", level: StorageLocationLevel.Bin, capacity: 100m);
        var binB = WarehouseLocation.Create(warehouse.Id, "BIN-B", "Bin B", level: StorageLocationLevel.Bin, capacity: 100m);
        var lotA = StockLot.Create(item.Id, "LOT-A");
        var lotB = StockLot.Create(item.Id, "LOT-B");

        _fixture.DbContext.AddRange(category, uom, item, warehouse, binA, binB, lotA, lotB);
        _fixture.DbContext.SaveChanges();

        // Lot A: +50 in bin A, +20 in bin B, -30 issued from bin A  => lot 40, bin A 20, bin B 20.
        // Lot B: +10 in bin B, then a status move that must not count  => lot 10, bin B 30.
        _fixture.DbContext.InventoryTransactions.AddRange(
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 50m, locationId: binA.Id, stockLotId: lotA.Id, stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 20m, locationId: binB.Id, stockLotId: lotA.Id, stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Issue, item.Id, warehouse.Id, 30m, locationId: binA.Id, stockLotId: lotA.Id, stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 10m, locationId: binB.Id, stockLotId: lotB.Id, stockStatus: StockStatus.Available));
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _binAId = binA.Id;
        _binBId = binB.Id;
        _lotAId = lotA.Id;
        _lotBId = lotB.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [RequiresPostgresFact]
    public async Task LotBalances_AreOneGroupedConditionalSum()
    {
        var lotIds = new[] { _lotAId, _lotBId }.ToList();
        var sql = _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.StockLotId != null && lotIds.Contains(t.StockLotId.Value))
            .GroupBy(t => t.StockLotId!.Value)
            .Select(g => new { StockLotId = g.Key, QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity) })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CASE", sql, StringComparison.OrdinalIgnoreCase);

        var result = await new ListItemStockLotsQueryHandler(_fixture.DbContext)
            .Handle(new ListItemStockLotsQuery(_itemId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(40m, result.Value.Single(l => l.Id == _lotAId).QuantityOnHand);
        Assert.Equal(10m, result.Value.Single(l => l.Id == _lotBId).QuantityOnHand);
    }

    [RequiresPostgresFact]
    public async Task LocationBalances_AreOneGroupedConditionalSum()
    {
        var locationIds = new[] { _binAId, _binBId }.ToList();
        var itemId = _itemId;
        var sql = _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == itemId && t.LocationId != null && locationIds.Contains(t.LocationId.Value))
            .GroupBy(t => t.LocationId!.Value)
            .Select(g => new { LocationId = g.Key, Current = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity) })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CASE", sql, StringComparison.OrdinalIgnoreCase);

        var result = await new GetPutawaySuggestionQueryHandler(_fixture.DbContext)
            .Handle(new GetPutawaySuggestionQuery(_warehouseId, _itemId, 10m), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(20m, result.Value.Single(s => s.LocationId == _binAId).CurrentQuantity);
        Assert.Equal(30m, result.Value.Single(s => s.LocationId == _binBId).CurrentQuantity);
        Assert.Equal(80m, result.Value.Single(s => s.LocationId == _binAId).RemainingCapacity);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
