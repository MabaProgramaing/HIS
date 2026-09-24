using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetStockMovementByWarehouse;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Dashboard;

public class GetStockMovementByWarehouseQueryHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _itemId;

    public GetStockMovementByWarehouseQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _itemId = item.Id;
    }

    private GetStockMovementByWarehouseQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(InventoryTransactionType type, Guid warehouseId, decimal quantity)
    {
        // Through PostLedgerTransactionAsync, which wraps the post in a transaction the way
        // TransactionBehavior does in production (HIS-181). Called directly, the handler took the
        // inventory advisory lock outside a transaction and it protected nothing.
        var result = await _fixture.PostLedgerTransactionAsync(
            new PostInventoryTransactionCommand(type, _itemId, warehouseId, quantity, null, null, null));

        Assert.True(result.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task Handle_NoWarehouses_ReturnsEmptyList()
    {
        var result = await CreateHandler().Handle(new GetStockMovementByWarehouseQuery(3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Warehouses);
    }

    [RequiresPostgresFact]
    public async Task Handle_NoTransactions_ReportsZeroForEveryWarehouse()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetStockMovementByWarehouseQuery(3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Warehouses);
        Assert.Equal(0m, result.Value.Warehouses[0].TotalInboundQuantity);
        Assert.Equal(0m, result.Value.Warehouses[0].TotalOutboundQuantity);
        Assert.Equal(0m, result.Value.Warehouses[0].NetChange);
    }

    [RequiresPostgresFact]
    public async Task Handle_ComputesInboundOutboundAndNetChangePerWarehouse()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        await PostAsync(InventoryTransactionType.Receipt, warehouse.Id, 100m);
        await PostAsync(InventoryTransactionType.Issue, warehouse.Id, 30m);
        await PostAsync(InventoryTransactionType.PositiveAdjustment, warehouse.Id, 5m);
        await PostAsync(InventoryTransactionType.NegativeAdjustment, warehouse.Id, 2m);

        var result = await CreateHandler().Handle(new GetStockMovementByWarehouseQuery(3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = result.Value.Warehouses[0];
        Assert.Equal(105m, line.TotalInboundQuantity);
        Assert.Equal(32m, line.TotalOutboundQuantity);
        Assert.Equal(73m, line.NetChange);
    }

    [RequiresPostgresFact]
    public async Task Handle_MultipleWarehouses_EachComputedIndependently()
    {
        var warehouse1 = Warehouse.Create("WH1", "Warehouse One");
        var warehouse2 = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.AddRange(warehouse1, warehouse2);
        _fixture.DbContext.SaveChanges();

        await PostAsync(InventoryTransactionType.Receipt, warehouse1.Id, 50m);
        await PostAsync(InventoryTransactionType.Receipt, warehouse2.Id, 20m);
        await PostAsync(InventoryTransactionType.Issue, warehouse2.Id, 5m);

        var result = await CreateHandler().Handle(new GetStockMovementByWarehouseQuery(3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Warehouses.Count);

        var wh1 = result.Value.Warehouses.Single(w => w.WarehouseId == warehouse1.Id);
        Assert.Equal(50m, wh1.TotalInboundQuantity);
        Assert.Equal(0m, wh1.TotalOutboundQuantity);

        var wh2 = result.Value.Warehouses.Single(w => w.WarehouseId == warehouse2.Id);
        Assert.Equal(20m, wh2.TotalInboundQuantity);
        Assert.Equal(5m, wh2.TotalOutboundQuantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_ExcludesInactiveWarehouses()
    {
        var inactiveWarehouse = Warehouse.Create("WH2", "Inactive Warehouse");
        inactiveWarehouse.Deactivate();
        _fixture.DbContext.Warehouses.Add(inactiveWarehouse);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetStockMovementByWarehouseQuery(3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Warehouses);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
