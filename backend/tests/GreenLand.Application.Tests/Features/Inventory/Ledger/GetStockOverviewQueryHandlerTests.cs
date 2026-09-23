using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

public class GetStockOverviewQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public GetStockOverviewQueryHandlerTests()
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

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
    }

    private GetStockOverviewQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(InventoryTransactionType type, decimal quantity, Guid? warehouseId = null)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(type, _itemId, warehouseId ?? _warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_NoTransactions_ReturnsEmptyResult()
    {
        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_MixOfInboundAndOutboundTransactionTypes_ComputesCorrectNetBalance()
    {
        // Exercises the exact conditional-sum-inside-GroupBy logic that failed to translate
        // against Postgres in production: mixing inbound (Receipt, PositiveAdjustment) and
        // outbound (Issue, NegativeAdjustment) types within the same (item, warehouse) group.
        await PostAsync(InventoryTransactionType.Receipt, 100m);
        await PostAsync(InventoryTransactionType.Issue, 30m);
        await PostAsync(InventoryTransactionType.PositiveAdjustment, 10m);
        await PostAsync(InventoryTransactionType.NegativeAdjustment, 5m);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(75m, result.Value[0].QuantityOnHand);
        Assert.Equal("ITEM1", result.Value[0].ItemCode);
        Assert.Equal("WH1", result.Value[0].WarehouseCode);
    }

    [Fact]
    public async Task Handle_ExcludeZeroBalanceDefault_OmitsFullyNettedItem()
    {
        await PostAsync(InventoryTransactionType.Receipt, 20m);
        await PostAsync(InventoryTransactionType.Issue, 20m);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, null, ExcludeZeroBalance: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_ExcludeZeroBalanceFalse_IncludesFullyNettedItem()
    {
        await PostAsync(InventoryTransactionType.Receipt, 20m);
        await PostAsync(InventoryTransactionType.Issue, 20m);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, null, ExcludeZeroBalance: false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(0m, result.Value[0].QuantityOnHand);
    }

    [Fact]
    public async Task Handle_FilterByWarehouseId_ExcludesOtherWarehouses()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        await PostAsync(InventoryTransactionType.Receipt, 10m);
        await PostAsync(InventoryTransactionType.Receipt, 5m, otherWarehouse.Id);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(_warehouseId, result.Value[0].WarehouseId);
        Assert.Equal(10m, result.Value[0].QuantityOnHand);
    }

    [Fact]
    public async Task Handle_SearchMatchesItemCodeOrName()
    {
        await PostAsync(InventoryTransactionType.Receipt, 10m);

        var matching = await CreateHandler().Handle(new GetStockOverviewQuery("ITEM1", null), CancellationToken.None);
        var nonMatching = await CreateHandler().Handle(new GetStockOverviewQuery("nonexistent", null), CancellationToken.None);

        Assert.True(matching.IsSuccess);
        Assert.Single(matching.Value);

        Assert.True(nonMatching.IsSuccess);
        Assert.Empty(nonMatching.Value);
    }

    [Fact]
    public async Task Handle_SameItemAcrossMultipleWarehouses_ReturnsIndependentBalances()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        await PostAsync(InventoryTransactionType.Receipt, 10m);
        await PostAsync(InventoryTransactionType.Receipt, 25m, otherWarehouse.Id);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(10m, result.Value.Single(l => l.WarehouseId == _warehouseId).QuantityOnHand);
        Assert.Equal(25m, result.Value.Single(l => l.WarehouseId == otherWarehouse.Id).QuantityOnHand);
    }

    [Fact]
    public async Task Handle_ProjectsItemAndWarehouseArabicNames()
    {
        var category = ItemCategory.Create("CAT-AR", "Cat AR");
        var uom = UnitOfMeasure.Create("BX", "Box");
        var item = Item.Create("ITEM-AR", "Arabic Item", category.Id, uom.Id, arabicName: "الصنف");
        var warehouse = Warehouse.Create("WH-AR", "Arabic Warehouse", arabicName: "المخزن");
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());
        Assert.True((await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 3m, null, null, null),
            CancellationToken.None)).IsSuccess);

        var result = await CreateHandler().Handle(new GetStockOverviewQuery(null, warehouse.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value);
        Assert.Equal("الصنف", line.ItemArabicName);
        Assert.Equal("المخزن", line.WarehouseArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
