using GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

public class CorrectTransactionReferenceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public CorrectTransactionReferenceCommandHandlerTests()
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

    private CorrectTransactionReferenceCommandHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CorrectsReferenceAndReasonCodeButNotQuantity()
    {
        var postResult = await CreatePostHandler().Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, "REQ-001-TYPO", "old-reason"),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CorrectTransactionReferenceCommand(postResult.Value, "REQ-001", "corrected-reason");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.InventoryTransactions.FindAsync(postResult.Value);
        Assert.Equal("REQ-001", transaction!.ReferenceNumber);
        Assert.Equal("corrected-reason", transaction.ReasonCode);
        Assert.Equal(10m, transaction.Quantity);
        Assert.Equal(InventoryTransactionType.Receipt, transaction.Type);
        Assert.Equal(_itemId, transaction.ItemId);
        Assert.Equal(_warehouseId, transaction.WarehouseId);
    }

    [Fact]
    public async Task Handle_WithNullFields_ClearsReferenceAndReasonCode()
    {
        var postResult = await CreatePostHandler().Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, "REQ-001", "reason"),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CorrectTransactionReferenceCommand(postResult.Value, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.InventoryTransactions.FindAsync(postResult.Value);
        Assert.Null(transaction!.ReferenceNumber);
        Assert.Null(transaction.ReasonCode);
    }

    [Fact]
    public async Task Handle_NonExistentTransaction_FailsNotFound()
    {
        var command = new CorrectTransactionReferenceCommand(Guid.NewGuid(), "REQ-001", "reason");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
