using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

public class ReverseInventoryTransactionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public ReverseInventoryTransactionCommandHandlerTests()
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

    private PostInventoryTransactionCommandHandler CreatePostHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

    private ReverseInventoryTransactionCommandHandler CreateReverseHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

    [Fact]
    public async Task Handle_ReversingAReceipt_RestoresBalanceToZero()
    {
        var postResult = await CreatePostHandler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var reverseResult = await CreateReverseHandler().Handle(
            new ReverseInventoryTransactionCommand(postResult.Value, "data-entry-error"),
            CancellationToken.None);

        Assert.True(reverseResult.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(0m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_ReversingAnIssue_RestoresIssuedQuantity()
    {
        var postHandler = CreatePostHandler();

        await postHandler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var issueResult = await postHandler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, null, null, null),
            CancellationToken.None);

        var reverseResult = await CreateReverseHandler().Handle(
            new ReverseInventoryTransactionCommand(issueResult.Value, "wrong-department"),
            CancellationToken.None);

        Assert.True(reverseResult.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);

        Assert.Equal(10m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_ReversingTheSameTransactionTwice_FailsOnSecondAttempt()
    {
        var postResult = await CreatePostHandler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var reverseHandler = CreateReverseHandler();

        var firstReversal = await reverseHandler.Handle(
            new ReverseInventoryTransactionCommand(postResult.Value, "reason"), CancellationToken.None);
        Assert.True(firstReversal.IsSuccess);

        var secondReversal = await reverseHandler.Handle(
            new ReverseInventoryTransactionCommand(postResult.Value, "reason"), CancellationToken.None);

        Assert.True(secondReversal.IsFailure);
        Assert.Equal("InventoryTransaction.AlreadyReversed", secondReversal.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReversingAReceiptWouldGoNegative_Fails()
    {
        var postHandler = CreatePostHandler();

        var receiptResult = await postHandler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        // Consume most of the stock so reversing the original receipt would drive the balance negative.
        await postHandler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 8m, null, null, null),
            CancellationToken.None);

        var reverseResult = await CreateReverseHandler().Handle(
            new ReverseInventoryTransactionCommand(receiptResult.Value, "reason"), CancellationToken.None);

        Assert.True(reverseResult.IsFailure);
        Assert.Equal("InventoryTransaction.InsufficientStock", reverseResult.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReversingNonExistentTransaction_FailsNotFound()
    {
        var result = await CreateReverseHandler().Handle(
            new ReverseInventoryTransactionCommand(Guid.NewGuid(), "reason"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
