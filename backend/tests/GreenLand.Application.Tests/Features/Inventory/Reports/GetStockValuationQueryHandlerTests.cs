using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

public class GetStockValuationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public GetStockValuationQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
    }

    private GetStockValuationQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateItemAsync(string code)
    {
        var item = Item.Create(code, $"{code} Name", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        return item.Id;
    }

    /// <summary>
    /// Posts on-hand quantity via the ledger (the only sanctioned way, matching PostInventoryTransactionCommandHandler)
    /// and separately records a GoodsReceipt with an explicit ReceivedAt/UnitCost for the cost history the valuation
    /// report reads -- decoupled like this because CreateGoodsReceiptCommand always stamps "now", so it cannot
    /// simulate multiple receipts landing on different historical dates the way this test needs.
    /// </summary>
    private async Task PostStockAsync(Guid itemId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, itemId, _warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private async Task RecordReceiptCostAsync(Guid itemId, decimal quantity, decimal? unitCost, DateTimeOffset receivedAt)
    {
        var po = PurchaseOrder.Create($"PO-{Guid.NewGuid():N}"[..24], _supplierId, _warehouseId);
        po.AddLine(itemId, quantity);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var poLineId = po.Lines.First().Id;

        var receipt = GoodsReceipt.Create(id => $"GRN-{id.ToString()[^8..]}", po.Id, po.WarehouseId, receivedAt);
        receipt.AddLine(poLineId, itemId, quantity, unitCost: unitCost);

        _fixture.DbContext.GoodsReceipts.Add(receipt);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ItemWithKnownCost_ComputesEstimatedValue()
    {
        var itemId = await CreateItemAsync("KNOWN1");

        await PostStockAsync(itemId, 20m);
        await RecordReceiptCostAsync(itemId, 20m, 5m, DateTimeOffset.UtcNow);

        var result = await CreateHandler().Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(itemId, line.ItemId);
        Assert.True(line.HasKnownCost);
        Assert.Equal(5m, line.UnitCost);
        Assert.Equal(20m, line.QuantityOnHand);
        Assert.Equal(100m, line.EstimatedValue);
        Assert.True(result.Value.IsApproximate);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.ApproximationNote));
    }

    [Fact]
    public async Task Handle_ItemWithoutReceiptCost_ShowsUnknownNotZero()
    {
        var itemId = await CreateItemAsync("UNKNOWN1");

        await PostStockAsync(itemId, 15m);
        await RecordReceiptCostAsync(itemId, 15m, null, DateTimeOffset.UtcNow);

        var result = await CreateHandler().Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(itemId, line.ItemId);
        Assert.False(line.HasKnownCost);
        Assert.Null(line.UnitCost);
        Assert.Null(line.EstimatedValue);
        Assert.Equal(15m, line.QuantityOnHand);
        Assert.Equal(1, result.Value.Summary.RowsWithUnknownCost);
        Assert.Equal(0, result.Value.Summary.RowsWithKnownCost);
    }

    [Fact]
    public async Task Handle_MultipleReceiptsAtDifferentCosts_UsesMostRecentByReceivedDate()
    {
        var itemId = await CreateItemAsync("MULTI1");

        await PostStockAsync(itemId, 20m);
        await RecordReceiptCostAsync(itemId, 10m, 4m, DateTimeOffset.UtcNow.AddDays(-10));
        await RecordReceiptCostAsync(itemId, 10m, 7m, DateTimeOffset.UtcNow);

        var result = await CreateHandler().Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(itemId, line.ItemId);
        Assert.Equal(7m, line.UnitCost);
        Assert.Equal(20m, line.QuantityOnHand);
        Assert.Equal(140m, line.EstimatedValue);
    }

    [Fact]
    public async Task Handle_MultiWarehouseBalances_AggregatePerWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        var itemId = await CreateItemAsync("MW1");

        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var wh1Result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);
        Assert.True(wh1Result.IsSuccess);

        var wh2Result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, itemId, otherWarehouse.Id, 5m, null, null, null),
            CancellationToken.None);
        Assert.True(wh2Result.IsSuccess);

        await RecordReceiptCostAsync(itemId, 15m, 3m, DateTimeOffset.UtcNow);

        var result = await CreateHandler().Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);

        var wh1Line = result.Value.Lines.First(l => l.WarehouseId == _warehouseId);
        var wh2Line = result.Value.Lines.First(l => l.WarehouseId == otherWarehouse.Id);

        // Same item, same last-known unit cost (3m) is used for both warehouses -- this report keys cost by
        // item only, not by (item, warehouse), matching its documented "last known cost" approximation.
        Assert.Equal(10m, wh1Line.QuantityOnHand);
        Assert.Equal(30m, wh1Line.EstimatedValue);

        Assert.Equal(5m, wh2Line.QuantityOnHand);
        Assert.Equal(15m, wh2Line.EstimatedValue);
    }

    [Fact]
    public async Task Handle_WarehouseFilter_OnlyReturnsThatWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        var itemId = await CreateItemAsync("FILT1");

        await PostStockAsync(itemId, 10m);
        await RecordReceiptCostAsync(itemId, 10m, 2m, DateTimeOffset.UtcNow);

        var result = await CreateHandler().Handle(new GetStockValuationQuery(otherWarehouse.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);

        var matchingResult = await CreateHandler().Handle(new GetStockValuationQuery(_warehouseId, null), CancellationToken.None);
        Assert.True(matchingResult.IsSuccess);
        Assert.Single(matchingResult.Value.Lines);
    }

    [Fact]
    public async Task Handle_NoStock_ReturnsEmptyResult()
    {
        var result = await CreateHandler().Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
        Assert.Equal(0, result.Value.Summary.TotalRows);
        Assert.Equal(0m, result.Value.Summary.TotalEstimatedValue);
    }

    public void Dispose() => _fixture.Dispose();
}
