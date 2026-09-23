using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

public class GetItemMovementAnalysisQueryHandlerTests : IDisposable
{
    // Postgres, not SQLite: the month grouping and the period comparisons now run in SQL on CreatedAt, a
    // DateTimeOffset the SQLite provider cannot compare or bucket (HIS-036).
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public GetItemMovementAnalysisQueryHandlerTests()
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

    private GetItemMovementAnalysisQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(InventoryTransactionType type, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(type, _itemId, _warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task Handle_NonExistentItem_ReturnsNotFound()
    {
        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFound", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Handle_NoTransactions_ReturnsZeroedAnalysis()
    {
        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value.CurrentStockOnHand);
        Assert.Equal(0m, result.Value.TotalIssuedInPeriod);
        Assert.Null(result.Value.DaysOfStockRemaining);
        Assert.Equal(12, result.Value.MonthlyBreakdown.Count);
    }

    [RequiresPostgresFact]
    public async Task Handle_ReceiptsAndIssues_ComputesCurrentStockOnHand()
    {
        await PostAsync(InventoryTransactionType.Receipt, 100m);
        await PostAsync(InventoryTransactionType.Issue, 30m);

        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(70m, result.Value.CurrentStockOnHand);
        Assert.Equal(30m, result.Value.TotalIssuedInPeriod);
        Assert.Equal(100m, result.Value.TotalReceivedInPeriod);
    }

    [RequiresPostgresFact]
    public async Task Handle_WithIssueHistory_ComputesDaysOfStockRemaining()
    {
        await PostAsync(InventoryTransactionType.Receipt, 300m);
        await PostAsync(InventoryTransactionType.Issue, 30m);

        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId, 12), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.DaysOfStockRemaining);
        Assert.True(result.Value.DaysOfStockRemaining > 0);
    }

    [RequiresPostgresFact]
    public async Task Handle_MonthlyBreakdown_HasRequestedMonthCount()
    {
        await PostAsync(InventoryTransactionType.Receipt, 50m);

        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId, 6), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.MonthlyBreakdown.Count);
        Assert.Equal(6, result.Value.MonthsAnalyzed);
    }

    [RequiresPostgresFact]
    public async Task Handle_CurrentMonthReceipt_ReflectedInLastMonthlyBucket()
    {
        await PostAsync(InventoryTransactionType.Receipt, 42m);

        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId, 3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lastMonth = result.Value.MonthlyBreakdown[^1];
        Assert.Equal(42m, lastMonth.ReceivedQuantity);
        Assert.Equal(42m, lastMonth.EndOfMonthBalance);
    }

    [RequiresPostgresFact]
    public async Task Handle_OutOfRangeMonthsBack_DefaultsToTwelve()
    {
        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId, 100), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(12, result.Value.MonthsAnalyzed);
    }

    [RequiresPostgresFact]
    public async Task Handle_WarehouseBreakdown_IncludesEachWarehouseWithActivity()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        await PostAsync(InventoryTransactionType.Receipt, 20m);

        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());
        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, otherWarehouse.Id, 15m, null, null, null),
            CancellationToken.None);

        var result = await CreateHandler().Handle(new GetItemMovementAnalysisQuery(_itemId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.WarehouseBreakdown.Count);
        Assert.Equal(35m, result.Value.CurrentStockOnHand);
    }

    public void Dispose() => _fixture.Dispose();
}
