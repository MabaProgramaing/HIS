using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

public class ListInventoryTransactionsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public ListInventoryTransactionsQueryHandlerTests()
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

    private ListInventoryTransactionsQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(Guid itemId, Guid warehouseId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, itemId, warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_NoTransactions_ReturnsEmptyPage()
    {
        var result = await CreateHandler().Handle(new ListInventoryTransactionsQuery(null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Handle_ReturnsTransactionWithJoinedItemAndWarehouseCodes()
    {
        await PostAsync(_itemId, _warehouseId, 5m);

        var result = await CreateHandler().Handle(new ListInventoryTransactionsQuery(null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("ITEM1", result.Value.Items[0].ItemCode);
        Assert.Equal("WH1", result.Value.Items[0].WarehouseCode);
    }

    [Fact]
    public async Task Handle_FilterByItemId_ExcludesOtherItems()
    {
        var otherItem = Item.Create("ITEM2", "Item Two", _fixture.DbContext.ItemCategories.First().Id, _fixture.DbContext.UnitsOfMeasure.First().Id);
        _fixture.DbContext.Items.Add(otherItem);
        _fixture.DbContext.SaveChanges();

        await PostAsync(_itemId, _warehouseId, 5m);
        await PostAsync(otherItem.Id, _warehouseId, 5m);

        var result = await CreateHandler().Handle(new ListInventoryTransactionsQuery(_itemId, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(_itemId, result.Value.Items[0].ItemId);
    }

    [Fact]
    public async Task Handle_FilterByWarehouseId_ExcludesOtherWarehouses()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        await PostAsync(_itemId, _warehouseId, 5m);
        await PostAsync(_itemId, otherWarehouse.Id, 5m);

        var result = await CreateHandler().Handle(new ListInventoryTransactionsQuery(null, _warehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(_warehouseId, result.Value.Items[0].WarehouseId);
    }

    // Guid.CreateVersion7() is time-ordered at millisecond granularity only; the sub-millisecond
    // bits are random, so two entities created faster than 1ms apart are not guaranteed to sort in
    // creation order. A tiny delay between posts keeps this test deterministic without weakening
    // what it's actually verifying (real-world traffic is nowhere near this dense).
    private static Task WaitForNextMillisecondAsync() => Task.Delay(2);

    [Fact]
    public async Task Handle_OrdersNewestFirst()
    {
        await PostAsync(_itemId, _warehouseId, 1m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 2m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 3m);

        var result = await CreateHandler().Handle(new ListInventoryTransactionsQuery(null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([3m, 2m, 1m], result.Value.Items.Select(i => i.Quantity));
    }

    [Fact]
    public async Task Handle_PageSizeLimitsResultsAndSetsNextCursor()
    {
        await PostAsync(_itemId, _warehouseId, 1m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 2m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 3m);

        var result = await CreateHandler().Handle(
            new ListInventoryTransactionsQuery(null, null, null, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.NotNull(result.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_AfterIdContinuesFromCursor()
    {
        await PostAsync(_itemId, _warehouseId, 1m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 2m);
        await WaitForNextMillisecondAsync();
        await PostAsync(_itemId, _warehouseId, 3m);

        var firstPage = await CreateHandler().Handle(
            new ListInventoryTransactionsQuery(null, null, null, PageSize: 2), CancellationToken.None);
        var secondPage = await CreateHandler().Handle(
            new ListInventoryTransactionsQuery(null, null, firstPage.Value.NextCursor, PageSize: 2), CancellationToken.None);

        Assert.True(secondPage.IsSuccess);
        Assert.Single(secondPage.Value.Items);
        Assert.Equal(1m, secondPage.Value.Items[0].Quantity);
        Assert.Null(secondPage.Value.NextCursor);
    }

    public void Dispose() => _fixture.Dispose();
}
