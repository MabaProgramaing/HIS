using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.InventoryAdjustments;

/// <summary>
/// Spec §24: an adjustment carries the mandatory before/after data and only touches the ledger
/// after authorization — never a direct balance edit.
/// </summary>
public class InventoryAdjustmentTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public InventoryAdjustmentTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        _fixture.DbContext.AddRange(category, uom, item, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _itemId = item.Id;
        _warehouseId = warehouse.Id;
    }

    private CreateInventoryAdjustmentCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private async Task<Guid> CreateAdjustment(decimal before, decimal after)
    {
        var result = await CreateHandler().Handle(
            new CreateInventoryAdjustmentCommand(_warehouseId, "Count variance",
                [new CreateInventoryAdjustmentLineInput(_itemId, null, null, StockStatus.Available, before, after, "COUNT_VARIANCE", null, null)]),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_RejectsAnUnknownReasonCode()
    {
        var result = await CreateHandler().Handle(
            new CreateInventoryAdjustmentCommand(_warehouseId, null,
                [new CreateInventoryAdjustmentLineInput(_itemId, null, null, StockStatus.Available, 10m, 8m, "MYSTERY", null, null)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryAdjustment.InvalidReasonCode", result.FirstError.Code);
    }

    [Fact]
    public async Task FullFlow_ProposeAuthorizePost_AppendsLedgerTransactionsAndUpdatesProjection()
    {
        var id = await CreateAdjustment(before: 100m, after: 90m); // −10

        var propose = new ProposeInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await propose.Handle(new ProposeInventoryAdjustmentCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // No published workflow definition in the fixture → stays Proposed, authorized inline.
        var status = await _fixture.DbContext.InventoryAdjustments.Where(a => a.Id == id).Select(a => a.Status).SingleAsync();
        Assert.Equal(InventoryAdjustmentStatus.Proposed, status);

        var authorize = new AuthorizeInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await authorize.Handle(new AuthorizeInventoryAdjustmentCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var post = new PostInventoryAdjustmentCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeDateTimeProvider());
        Assert.True((await post.Handle(new PostInventoryAdjustmentCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var tx = await _fixture.DbContext.InventoryTransactions.SingleAsync();
        Assert.Equal(InventoryTransactionType.NegativeAdjustment, tx.Type);
        Assert.Equal(10m, tx.Quantity);
        Assert.Equal("COUNT_VARIANCE", tx.ReasonCode);

        var projected = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId).SumAsync(b => b.QuantityOnHand);
        Assert.Equal(-10m, projected);

        var finalStatus = await _fixture.DbContext.InventoryAdjustments.Where(a => a.Id == id).Select(a => a.Status).SingleAsync();
        Assert.Equal(InventoryAdjustmentStatus.Posted, finalStatus);
    }

    [Fact]
    public async Task Post_BeforeAuthorization_Fails()
    {
        var id = await CreateAdjustment(before: 50m, after: 55m);

        var post = new PostInventoryAdjustmentCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeDateTimeProvider());
        var result = await post.Handle(new PostInventoryAdjustmentCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryAdjustment.NotAuthorized", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.InventoryTransactions.ToListAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
