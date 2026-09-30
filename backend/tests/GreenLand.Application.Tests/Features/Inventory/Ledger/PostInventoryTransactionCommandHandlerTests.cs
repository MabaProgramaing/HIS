using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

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
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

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

    [Fact]
    public async Task Handle_InboundOnLotTrackedItem_WithoutLotNumber_FailsValidation()
    {
        var category = ItemCategory.Create("CAT2", "Category 2");
        var uom = UnitOfMeasure.Create("EA2", "Each 2");
        var item = Item.Create("LOTITEM", "Lot Item", category.Id, uom.Id, lotTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, item.Id, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.LotNumberRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InboundOnExpiryTrackedItem_WithoutExpiryDate_FailsValidation()
    {
        var category = ItemCategory.Create("CAT3", "Category 3");
        var uom = UnitOfMeasure.Create("EA3", "Each 3");
        var item = Item.Create("EXPITEM", "Expiry Item", category.Id, uom.Id, expiryTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, item.Id, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.ExpiryDateRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InboundOnLotAndExpiryTrackedItem_WithBothProvided_Succeeds()
    {
        var category = ItemCategory.Create("CAT4", "Category 4");
        var uom = UnitOfMeasure.Create("EA4", "Each 4");
        var item = Item.Create("BOTHITEM", "Both Item", category.Id, uom.Id, lotTrackingRequired: true, expiryTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Receipt, item.Id, _warehouseId, 10m, null, null, null,
                LotNumber: "LOT-1", ExpiryDate: new DateOnly(2027, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_OutboundOnLotTrackedItem_WithoutLotNumber_StillSucceeds()
    {
        var category = ItemCategory.Create("CAT5", "Category 5");
        var uom = UnitOfMeasure.Create("EA5", "Each 5");
        var item = Item.Create("LOTITEM2", "Lot Item 2", category.Id, uom.Id, lotTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Receipt, item.Id, _warehouseId, 10m, null, null, null,
                LotNumber: "LOT-1"),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, item.Id, _warehouseId, 4m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_IssueWithDestinationWarehouse_PersistsDestination()
    {
        var destinationWarehouse = Warehouse.Create("DEPT1", "Ward One", WarehouseType.DepartmentalStore);
        _fixture.DbContext.Warehouses.Add(destinationWarehouse);
        _fixture.DbContext.SaveChanges();

        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, null, null, null,
                DestinationWarehouseId: destinationWarehouse.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var posted = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .FirstAsync(t => t.Id == result.Value);

        Assert.Equal(destinationWarehouse.Id, posted.DestinationWarehouseId);
    }

    [Fact]
    public async Task Handle_IssueWithoutDestinationWarehouse_StaysNull()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var posted = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .FirstAsync(t => t.Id == result.Value);

        Assert.Null(posted.DestinationWarehouseId);
    }

    [Fact]
    public async Task Handle_WithNonExistentDestinationWarehouse_FailsValidation()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, null, null),
            CancellationToken.None);

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(
                InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, null, null, null,
                DestinationWarehouseId: Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InvalidDestinationWarehouse", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
