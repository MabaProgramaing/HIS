using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

public class PostInventoryTransactionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public PostInventoryTransactionCommandHandlerTests()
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

    private PostInventoryTransactionCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

    [Fact]
    public async Task Handle_PostingReceipt_IncreasesBalance()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, "PO-1", null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(10m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_IssueWithSufficientStock_Succeeds()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, null, null, "ward-issue"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(6m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_IssueExceedingOnHand_FailsAndDoesNotPostTransaction()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 5m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 6m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InsufficientStock", result.FirstError.Code);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(5m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_IssueOnZeroBalance_Fails()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 1m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InsufficientStock", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_IssueLeavingExactlyZero_Succeeds()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 5m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 5m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(0m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_WithNonExistentItem_FailsValidation()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, Guid.NewGuid(), _warehouseId, 1m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithNonExistentWarehouse_FailsValidation()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, Guid.NewGuid(), 1m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InvalidWarehouse", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
