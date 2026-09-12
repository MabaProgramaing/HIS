using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetConsumptionTrend;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Dashboard;

public class GetConsumptionTrendQueryHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;

    public GetConsumptionTrendQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
        _itemId = item.Id;
    }

    private GetConsumptionTrendQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostAsync(InventoryTransactionType type, decimal quantity, DateTimeOffset? backdateTo = null)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(type, _itemId, _warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        if (backdateTo is { } date)
        {
            var transaction = _fixture.DbContext.InventoryTransactions.Single(t => t.Id == result.Value);
            transaction.CreatedAt = date;
            _fixture.DbContext.SaveChanges();
        }
    }

    [RequiresPostgresFact]
    public async Task Handle_NoTransactions_ReturnsZeroForEveryMonth()
    {
        var result = await CreateHandler().Handle(new GetConsumptionTrendQuery(3, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.MonthlyTrend.Count);
        Assert.All(result.Value.MonthlyTrend, m => Assert.Equal(0m, m.TotalIssuedQuantity));
    }

    [RequiresPostgresFact]
    public async Task Handle_BucketsIssuedQuantityIntoCurrentMonth()
    {
        await PostAsync(InventoryTransactionType.Receipt, 100m);
        await PostAsync(InventoryTransactionType.Issue, 15m);

        var result = await CreateHandler().Handle(new GetConsumptionTrendQuery(3, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var now = DateTimeOffset.UtcNow;
        var currentMonth = result.Value.MonthlyTrend.Last();
        Assert.Equal(now.Year, currentMonth.Year);
        Assert.Equal(now.Month, currentMonth.Month);
        Assert.Equal(15m, currentMonth.TotalIssuedQuantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_BucketsAcrossYearBoundaryCorrectly()
    {
        await PostAsync(InventoryTransactionType.Receipt, 100m);

        var now = DateTimeOffset.UtcNow;
        var currentMonthStart = new DateTimeOffset(now.Year, now.Month, 1, 12, 0, 0, TimeSpan.Zero);
        var monthsBack = 14;
        var oldestMonthStart = currentMonthStart.AddMonths(-(monthsBack - 1));

        await PostAsync(InventoryTransactionType.Issue, 7m, oldestMonthStart);

        var result = await CreateHandler().Handle(new GetConsumptionTrendQuery(monthsBack, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(monthsBack, result.Value.MonthlyTrend.Count);
        var oldestBucket = result.Value.MonthlyTrend.First();
        Assert.Equal(oldestMonthStart.Year, oldestBucket.Year);
        Assert.Equal(oldestMonthStart.Month, oldestBucket.Month);
        Assert.Equal(7m, oldestBucket.TotalIssuedQuantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_FilterByItemId_ExcludesOtherItems()
    {
        var otherItem = Item.Create("ITEM2", "Item Two", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(otherItem);
        _fixture.DbContext.SaveChanges();

        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());
        await handler.Handle(new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, otherItem.Id, _warehouseId, 50m, null, null, null), CancellationToken.None);
        await handler.Handle(new PostInventoryTransactionCommand(InventoryTransactionType.Issue, otherItem.Id, _warehouseId, 30m, null, null, null), CancellationToken.None);

        await PostAsync(InventoryTransactionType.Receipt, 50m);
        await PostAsync(InventoryTransactionType.Issue, 5m);

        var result = await CreateHandler().Handle(new GetConsumptionTrendQuery(3, _itemId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, result.Value.MonthlyTrend.Last().TotalIssuedQuantity);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
