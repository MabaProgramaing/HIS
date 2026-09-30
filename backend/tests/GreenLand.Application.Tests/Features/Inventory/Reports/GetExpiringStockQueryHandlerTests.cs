using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

public class GetExpiringStockQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;

    public GetExpiringStockQueryHandlerTests()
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

    private GetExpiringStockQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateItemAsync(string code)
    {
        var item = Item.Create(code, code, _categoryId, _uomId, lotTrackingRequired: true, expiryTrackingRequired: true);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        return item.Id;
    }

    private async Task PostReceiptAsync(Guid itemId, decimal quantity, string lotNumber, DateOnly expiryDate)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Receipt, itemId, _warehouseId, quantity, null, null, null,
                LotNumber: lotNumber, ExpiryDate: expiryDate),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_NoTransactions_ReturnsEmpty()
    {
        var result = await CreateHandler().Handle(new GetExpiringStockQuery(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [Fact]
    public async Task Handle_LotExpiringWithinWindow_IsReported()
    {
        var itemId = await CreateItemAsync("EXP1");
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        await PostReceiptAsync(itemId, 10m, "LOT-1", expiryDate);

        var result = await CreateHandler().Handle(new GetExpiringStockQuery(null, WithinDays: 90), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Lines);
        Assert.Equal("LOT-1", result.Value.Lines[0].LotNumber);
        Assert.Equal(10m, result.Value.Lines[0].QuantityOnHand);
        Assert.Equal(expiryDate, result.Value.Lines[0].ExpiryDate);
    }

    [Fact]
    public async Task Handle_LotExpiringOutsideWindow_IsExcluded()
    {
        var itemId = await CreateItemAsync("EXP2");
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(200);
        await PostReceiptAsync(itemId, 10m, "LOT-2", expiryDate);

        var result = await CreateHandler().Handle(new GetExpiringStockQuery(null, WithinDays: 90), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [Fact]
    public async Task Handle_LotFullyIssuedOut_IsExcludedAsZeroBalance()
    {
        var itemId = await CreateItemAsync("EXP3");
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        await PostReceiptAsync(itemId, 10m, "LOT-3", expiryDate);

        var issueHandler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());
        var issueResult = await issueHandler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Issue, itemId, _warehouseId, 10m, null, null, null,
                LotNumber: "LOT-3", ExpiryDate: expiryDate),
            CancellationToken.None);
        Assert.True(issueResult.IsSuccess);

        var result = await CreateHandler().Handle(new GetExpiringStockQuery(null, WithinDays: 90), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [Fact]
    public async Task Handle_RespectsCustomWithinDaysParameter()
    {
        var itemId = await CreateItemAsync("EXP4");
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(45);
        await PostReceiptAsync(itemId, 5m, "LOT-4", expiryDate);

        var narrowResult = await CreateHandler().Handle(new GetExpiringStockQuery(null, WithinDays: 30), CancellationToken.None);
        var wideResult = await CreateHandler().Handle(new GetExpiringStockQuery(null, WithinDays: 60), CancellationToken.None);

        Assert.Empty(narrowResult.Value.Lines);
        Assert.Single(wideResult.Value.Lines);
    }

    [Fact]
    public async Task Handle_FilterByWarehouseId_OnlyReportsThatWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        var itemId = await CreateItemAsync("EXP5");
        var expiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        await PostReceiptAsync(itemId, 5m, "LOT-5", expiryDate);

        var result = await CreateHandler().Handle(new GetExpiringStockQuery(otherWarehouse.Id, WithinDays: 90), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    public void Dispose() => _fixture.Dispose();
}
