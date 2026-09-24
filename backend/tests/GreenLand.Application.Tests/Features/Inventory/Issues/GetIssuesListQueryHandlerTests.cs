using GreenLand.Application.Features.Inventory.Issues.Queries.GetIssuesList;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Issues;

public class GetIssuesListQueryHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _warehouse2Id;
    private readonly Guid _itemId;
    private readonly Guid _item2Id;

    public GetIssuesListQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var warehouse2 = Warehouse.Create("WH2", "Warehouse Two");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var item2 = Item.Create("ITEM2", "Item Two", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.AddRange(warehouse, warehouse2);
        _fixture.DbContext.Items.AddRange(item, item2);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
        _warehouse2Id = warehouse2.Id;
        _itemId = item.Id;
        _item2Id = item2.Id;
    }

    private GetIssuesListQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostTransactionAsync(
        InventoryTransactionType type, Guid itemId, Guid warehouseId, decimal quantity, Guid? destinationWarehouseId = null)
    {
        // Through PostLedgerTransactionAsync, which wraps the post in a transaction the way
        // TransactionBehavior does in production (HIS-181). Called directly, the handler took the
        // inventory advisory lock outside a transaction and it protected nothing.
        var result = await _fixture.PostLedgerTransactionAsync(
            new PostInventoryTransactionCommand(
                type, itemId, warehouseId, quantity, null, null, null, DestinationWarehouseId: destinationWarehouseId));

        Assert.True(result.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task Handle_OnlyReturnsIssueTypeTransactions()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);
        await PostTransactionAsync(InventoryTransactionType.PositiveAdjustment, _itemId, _warehouseId, 5m);

        var result = await CreateHandler().Handle(new GetIssuesListQuery(null, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(10m, result.Value.Items[0].Quantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_FiltersByWarehouse()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouse2Id, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouse2Id, 20m);

        var result = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, _warehouseId, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(_warehouseId, result.Value.Items[0].WarehouseId);
        Assert.Equal(10m, result.Value.Items[0].Quantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_FiltersByItem()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Receipt, _item2Id, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _item2Id, _warehouseId, 20m);

        var result = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, _item2Id, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(_item2Id, result.Value.Items[0].ItemId);
        Assert.Equal(20m, result.Value.Items[0].Quantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_FiltersByDateRange()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var yesterday = today.AddDays(-1);
        var tomorrow = today.AddDays(1);

        var inRange = await CreateHandler().Handle(
            new GetIssuesListQuery(yesterday, tomorrow, null, null, null, null), CancellationToken.None);
        Assert.True(inRange.IsSuccess);
        Assert.Single(inRange.Value.Items);

        var outOfRange = await CreateHandler().Handle(
            new GetIssuesListQuery(tomorrow, tomorrow.AddDays(5), null, null, null, null), CancellationToken.None);
        Assert.True(outOfRange.IsSuccess);
        Assert.Empty(outOfRange.Value.Items);
    }

    [RequiresPostgresFact]
    public async Task Handle_Pagination_ReturnsCursorAndRespectsPageSize()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 1000m);

        for (var i = 0; i < 5; i++)
            await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 1m);

        var firstPage = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, null, null, null, PageSize: 2), CancellationToken.None);

        Assert.True(firstPage.IsSuccess);
        Assert.Equal(2, firstPage.Value.Items.Count);
        Assert.True(firstPage.Value.HasMore);
        Assert.NotNull(firstPage.Value.NextCursor);

        var secondPage = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, null, null, firstPage.Value.NextCursor, PageSize: 2), CancellationToken.None);

        Assert.True(secondPage.IsSuccess);
        Assert.Equal(2, secondPage.Value.Items.Count);
        Assert.DoesNotContain(secondPage.Value.Items, i => firstPage.Value.Items.Any(f => f.Id == i.Id));
    }

    [RequiresPostgresFact]
    public async Task Handle_NoIssues_ReturnsEmptyResult()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);

        var result = await CreateHandler().Handle(new GetIssuesListQuery(null, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.False(result.Value.HasMore);
    }

    [RequiresPostgresFact]
    public async Task Handle_FiltersByDestinationWarehouse_AndResolvesDestinationName()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m, destinationWarehouseId: _warehouse2Id);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 20m);

        var result = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, null, _warehouse2Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(10m, result.Value.Items[0].Quantity);
        Assert.Equal(_warehouse2Id, result.Value.Items[0].DestinationWarehouseId);
        Assert.Equal("WH2", result.Value.Items[0].DestinationWarehouseCode);
        Assert.Equal("Warehouse Two", result.Value.Items[0].DestinationWarehouseName);
    }

    [RequiresPostgresFact]
    public async Task Handle_HistoricalRowWithoutStructuredDestination_LeavesDestinationFieldsNull()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);

        var result = await CreateHandler().Handle(new GetIssuesListQuery(null, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Null(result.Value.Items[0].DestinationWarehouseId);
        Assert.Null(result.Value.Items[0].DestinationWarehouseCode);
        Assert.Null(result.Value.Items[0].DestinationWarehouseName);
    }

    [RequiresPostgresFact]
    public async Task Handle_FiltersByExecutedBy()
    {
        await PostTransactionAsync(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        await PostTransactionAsync(InventoryTransactionType.Issue, _itemId, _warehouseId, 10m);

        var issue = _fixture.DbContext.InventoryTransactions.Single(t => t.Type == InventoryTransactionType.Issue);
        issue.CreatedBy = "alice";
        _fixture.DbContext.SaveChanges();

        var matching = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, null, null, null, ExecutedBy: "alice"), CancellationToken.None);

        Assert.True(matching.IsSuccess);
        Assert.Single(matching.Value.Items);
        Assert.Equal("alice", matching.Value.Items[0].CreatedBy);

        var noMatch = await CreateHandler().Handle(
            new GetIssuesListQuery(null, null, null, null, null, null, ExecutedBy: "bob"), CancellationToken.None);

        Assert.True(noMatch.IsSuccess);
        Assert.Empty(noMatch.Value.Items);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
