using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetTopConsumedItems;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Dashboard;

public class GetTopConsumedItemsQueryHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;

    public GetTopConsumedItemsQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
    }

    private GetTopConsumedItemsQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(InventoryTransactionType type, Guid itemId, Guid warehouseId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(type, itemId, warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private Item CreateItem(string code, string name)
    {
        var item = Item.Create(code, name, _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        return item;
    }

    [RequiresPostgresFact]
    public async Task Handle_NoIssues_ReturnsEmptyList()
    {
        CreateItem("ITEM1", "Item One");

        var result = await CreateHandler().Handle(new GetTopConsumedItemsQuery(10, 3, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [RequiresPostgresFact]
    public async Task Handle_RanksItemsByTotalQuantityIssuedDescending()
    {
        var itemA = CreateItem("A1", "Item A");
        var itemB = CreateItem("B1", "Item B");

        await PostAsync(InventoryTransactionType.Receipt, itemA.Id, _warehouseId, 100m);
        await PostAsync(InventoryTransactionType.Receipt, itemB.Id, _warehouseId, 100m);

        await PostAsync(InventoryTransactionType.Issue, itemA.Id, _warehouseId, 5m);
        await PostAsync(InventoryTransactionType.Issue, itemB.Id, _warehouseId, 20m);

        var result = await CreateHandler().Handle(new GetTopConsumedItemsQuery(10, 3, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(itemB.Id, result.Value.Items[0].ItemId);
        Assert.Equal(1, result.Value.Items[0].Rank);
        Assert.Equal(20m, result.Value.Items[0].TotalQuantityIssued);
        Assert.Equal(itemA.Id, result.Value.Items[1].ItemId);
        Assert.Equal(2, result.Value.Items[1].Rank);
    }

    [RequiresPostgresFact]
    public async Task Handle_RespectsTopLimit()
    {
        var itemA = CreateItem("A1", "Item A");
        var itemB = CreateItem("B1", "Item B");
        var itemC = CreateItem("C1", "Item C");

        foreach (var item in new[] { itemA, itemB, itemC })
        {
            await PostAsync(InventoryTransactionType.Receipt, item.Id, _warehouseId, 100m);
            await PostAsync(InventoryTransactionType.Issue, item.Id, _warehouseId, 1m);
        }

        var result = await CreateHandler().Handle(new GetTopConsumedItemsQuery(2, 3, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
    }

    [RequiresPostgresFact]
    public async Task Handle_FilterByWarehouseId_OnlyCountsThatWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        var item = CreateItem("A1", "Item A");

        await PostAsync(InventoryTransactionType.Receipt, item.Id, _warehouseId, 50m);
        await PostAsync(InventoryTransactionType.Receipt, item.Id, otherWarehouse.Id, 50m);

        await PostAsync(InventoryTransactionType.Issue, item.Id, _warehouseId, 10m);
        await PostAsync(InventoryTransactionType.Issue, item.Id, otherWarehouse.Id, 40m);

        var result = await CreateHandler().Handle(new GetTopConsumedItemsQuery(10, 3, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(10m, result.Value.Items[0].TotalQuantityIssued);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
