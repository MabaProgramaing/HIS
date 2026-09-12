using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.VoidWarehouseTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseTransfers;

public class VoidWarehouseTransferCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemAId;
    private readonly Guid _sourceWarehouseId;
    private readonly Guid _destinationWarehouseId;

    public VoidWarehouseTransferCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITEMA", "Item A", category.Id, uom.Id);
        var source = Warehouse.Create("WH-SRC", "Source Warehouse");
        var destination = Warehouse.Create("WH-DST", "Destination Warehouse");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(itemA);
        _fixture.DbContext.Warehouses.AddRange(source, destination);
        _fixture.DbContext.SaveChanges();

        _itemAId = itemA.Id;
        _sourceWarehouseId = source.Id;
        _destinationWarehouseId = destination.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task PostOpeningBalanceAsync(Guid itemId, Guid warehouseId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, itemId, warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private async Task<Guid> CreateTransferAsync(decimal quantity)
    {
        var handler = new CreateWarehouseTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator);

        var result = await handler.Handle(
            new CreateWarehouseTransferCommand(
                _sourceWarehouseId, _destinationWarehouseId, "REF-1", [new CreateWarehouseTransferLineInput(_itemAId, quantity)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private VoidWarehouseTransferCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

    private async Task<decimal> GetBalanceAsync(Guid itemId, Guid warehouseId)
    {
        var rows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == itemId && t.WarehouseId == warehouseId)
            .ToListAsync();

        return rows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
    }

    [Fact]
    public async Task Handle_CompletedTransfer_ReversesLedgerAndVoidsTransfer()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 20m);
        var transferId = await CreateTransferAsync(8m);

        var result = await CreateHandler().Handle(new VoidWarehouseTransferCommand(transferId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        Assert.Equal(20m, await GetBalanceAsync(_itemAId, _sourceWarehouseId));
        Assert.Equal(0m, await GetBalanceAsync(_itemAId, _destinationWarehouseId));

        var transfer = await _fixture.DbContext.WarehouseTransfers.FirstAsync(t => t.Id == transferId);
        Assert.Equal(WarehouseTransferStatus.Voided, transfer.Status);
    }

    [Fact]
    public async Task Handle_AlreadyVoidedTransfer_Rejected()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 20m);
        var transferId = await CreateTransferAsync(8m);

        var firstVoid = await CreateHandler().Handle(new VoidWarehouseTransferCommand(transferId), CancellationToken.None);
        Assert.True(firstVoid.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var secondVoid = await CreateHandler().Handle(new VoidWarehouseTransferCommand(transferId), CancellationToken.None);

        Assert.True(secondVoid.IsFailure);
        Assert.Equal("WarehouseTransfer.NotCompleted", secondVoid.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WouldDriveDestinationBalanceNegative_Rejected()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 20m);
        var transferId = await CreateTransferAsync(8m);

        // Transfer 6 of the 8 units that landed at the destination onward elsewhere before
        // attempting the void -- only 2 remain there, so reversing the full 8-unit transfer would
        // drive the destination's balance to -6.
        var thirdWarehouse = Warehouse.Create("WH-THIRD", "Third Warehouse");
        _fixture.DbContext.Warehouses.Add(thirdWarehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var onwardTransfer = new CreateWarehouseTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator);
        var onwardResult = await onwardTransfer.Handle(
            new CreateWarehouseTransferCommand(
                _destinationWarehouseId, thirdWarehouse.Id, null, [new CreateWarehouseTransferLineInput(_itemAId, 6m)]),
            CancellationToken.None);
        Assert.True(onwardResult.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new VoidWarehouseTransferCommand(transferId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.VoidWouldGoNegative", result.FirstError.Code);

        var transfer = await _fixture.DbContext.WarehouseTransfers.FirstAsync(t => t.Id == transferId);
        Assert.Equal(WarehouseTransferStatus.Completed, transfer.Status);
    }

    [Fact]
    public async Task Handle_NonExistentTransfer_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new VoidWarehouseTransferCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
