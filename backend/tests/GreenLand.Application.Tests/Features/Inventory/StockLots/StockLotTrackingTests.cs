using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.StockLots;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.StockLots;

/// <summary>Spec §35: a lotted receipt creates a real StockLot; balance can be reported by lot.</summary>
public class StockLotTrackingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public StockLotTrackingTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id, lotTrackingRequired: true, expiryTrackingRequired: true);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        _fixture.DbContext.AddRange(category, uom, item, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _itemId = item.Id;
        _warehouseId = warehouse.Id;
    }

    private PostInventoryTransactionCommandHandler PostHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

    [Fact]
    public async Task PostingALottedReceipt_CreatesTheStockLotAndLinksTheTransaction()
    {
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);
        var result = await PostHandler().Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.OpeningBalance, _itemId, _warehouseId, 100m, null, null, null,
                LotNumber: "LOT-A", ExpiryDate: expiry),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var lot = await _fixture.DbContext.StockLots.SingleAsync();
        Assert.Equal("LOT-A", lot.LotNumber);
        Assert.Equal(expiry, lot.ExpiryDate);

        var tx = await _fixture.DbContext.InventoryTransactions.SingleAsync();
        Assert.Equal(lot.Id, tx.StockLotId);
    }

    [Fact]
    public async Task PostingASecondMovementForTheSameLotNumber_ReusesTheLot()
    {
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);
        await PostHandler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, _itemId, _warehouseId, 100m, null, null, null,
                LotNumber: "LOT-B", ExpiryDate: expiry),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await PostHandler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 50m, null, null, null,
                LotNumber: "LOT-B", ExpiryDate: expiry),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, await _fixture.DbContext.StockLots.CountAsync());
    }

    [Fact]
    public async Task ListItemStockLots_ReportsOnHandQuantityPerLot_ExpiryOrdered()
    {
        var soon = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var later = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(300);
        await PostHandler().Handle(new PostInventoryTransactionCommand(
            InventoryTransactionType.OpeningBalance, _itemId, _warehouseId, 40m, null, null, null, LotNumber: "LATER", ExpiryDate: later),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await PostHandler().Handle(new PostInventoryTransactionCommand(
            InventoryTransactionType.OpeningBalance, _itemId, _warehouseId, 10m, null, null, null, LotNumber: "SOON", ExpiryDate: soon),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ListItemStockLotsQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new ListItemStockLotsQuery(_itemId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("SOON", result.Value[0].LotNumber); // nearest expiry first
        Assert.Equal(10m, result.Value[0].QuantityOnHand);
        Assert.Equal(40m, result.Value[1].QuantityOnHand);
    }

    public void Dispose() => _fixture.Dispose();
}
