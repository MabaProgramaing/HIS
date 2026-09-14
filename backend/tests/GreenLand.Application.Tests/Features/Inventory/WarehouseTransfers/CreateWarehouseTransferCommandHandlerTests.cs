using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseTransfers;

public class CreateWarehouseTransferCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemAId;
    private readonly Guid _itemBId;
    private readonly Guid _sourceWarehouseId;
    private readonly Guid _destinationWarehouseId;

    public CreateWarehouseTransferCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITEMA", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITEMB", "Item B", category.Id, uom.Id);
        var source = Warehouse.Create("WH-SRC", "Source Warehouse");
        var destination = Warehouse.Create("WH-DST", "Destination Warehouse");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(itemA, itemB);
        _fixture.DbContext.Warehouses.AddRange(source, destination);
        _fixture.DbContext.SaveChanges();

        _itemAId = itemA.Id;
        _itemBId = itemB.Id;
        _sourceWarehouseId = source.Id;
        _destinationWarehouseId = destination.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateWarehouseTransferCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator);

    private async Task PostOpeningBalanceAsync(Guid itemId, Guid warehouseId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, itemId, warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_SufficientStock_PostsTransferOutAndTransferInLegs()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 20m);

        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, _destinationWarehouseId, "REF-1", [new CreateWarehouseTransferLineInput(_itemAId, 8m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transfer = await _fixture.DbContext.WarehouseTransfers
            .Include(t => t.Lines)
            .FirstAsync(t => t.Id == result.Value);

        Assert.Equal(WarehouseTransferStatus.Completed, transfer.Status);
        Assert.Single(transfer.Lines);

        var transferOut = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.TransferOut && t.ItemId == _itemAId && t.WarehouseId == _sourceWarehouseId);
        var transferIn = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.TransferIn && t.ItemId == _itemAId && t.WarehouseId == _destinationWarehouseId);

        Assert.Equal(8m, transferOut.Quantity);
        Assert.Equal(8m, transferIn.Quantity);
        Assert.Equal(transfer.Number, transferOut.ReferenceNumber);
        Assert.Equal(transfer.Number, transferIn.ReferenceNumber);
    }

    [Fact]
    public async Task Handle_SufficientStock_UpdatesBothWarehouseBalances()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 20m);

        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, _destinationWarehouseId, null, [new CreateWarehouseTransferLineInput(_itemAId, 8m)]);

        await CreateHandler().Handle(command, CancellationToken.None);

        var sourceRows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemAId && t.WarehouseId == _sourceWarehouseId)
            .ToListAsync();
        var destinationRows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemAId && t.WarehouseId == _destinationWarehouseId)
            .ToListAsync();

        var sourceBalance = sourceRows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
        var destinationBalance = destinationRows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);

        Assert.Equal(12m, sourceBalance);
        Assert.Equal(8m, destinationBalance);
    }

    [Fact]
    public async Task Handle_InsufficientStockOnOneLine_FailsWithNoPartialState()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 5m);

        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, _destinationWarehouseId, null, [new CreateWarehouseTransferLineInput(_itemAId, 10m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.InsufficientStock", result.FirstError.Code);

        Assert.False(await _fixture.DbContext.WarehouseTransfers.AnyAsync());
        Assert.False(await _fixture.DbContext.InventoryTransactions.AnyAsync(t =>
            t.Type == InventoryTransactionType.TransferOut || t.Type == InventoryTransactionType.TransferIn));
    }

    [Fact]
    public async Task Handle_InsufficientStockOnMultipleLines_AggregatesAllShortfallsInOneError()
    {
        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 2m);
        await PostOpeningBalanceAsync(_itemBId, _sourceWarehouseId, 3m);

        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId,
            _destinationWarehouseId,
            null,
            [
                new CreateWarehouseTransferLineInput(_itemAId, 10m),
                new CreateWarehouseTransferLineInput(_itemBId, 20m)
            ]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.InsufficientStock", result.FirstError.Code);
        Assert.Contains("ITEMA", result.FirstError.Message);
        Assert.Contains("ITEMB", result.FirstError.Message);
    }

    [Fact]
    public async Task Handle_DepartmentalStoreDestination_PostsTransferAndUpdatesDestinationBalance()
    {
        // Proves the general "hospital department as a transfer destination" mechanism (Phase 15):
        // a DepartmentalStore-type warehouse (e.g. a Pharmacy department) is just a normal
        // WarehouseTransfer destination -- no special-casing exists or is needed in the handler.
        var department = Warehouse.Create("WH-PHARM", "Main Pharmacy", WarehouseType.DepartmentalStore, isDepartmentDestination: true);
        _fixture.DbContext.Warehouses.Add(department);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await PostOpeningBalanceAsync(_itemAId, _sourceWarehouseId, 15m);

        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, department.Id, "REF-PHARM-1", [new CreateWarehouseTransferLineInput(_itemAId, 6m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transfer = await _fixture.DbContext.WarehouseTransfers
            .Include(t => t.Lines)
            .FirstAsync(t => t.Id == result.Value);

        Assert.Equal(WarehouseTransferStatus.Completed, transfer.Status);
        Assert.Single(transfer.Lines);

        var transferOut = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.TransferOut && t.ItemId == _itemAId && t.WarehouseId == _sourceWarehouseId);
        var transferIn = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.TransferIn && t.ItemId == _itemAId && t.WarehouseId == department.Id);

        Assert.Equal(6m, transferOut.Quantity);
        Assert.Equal(6m, transferIn.Quantity);
        Assert.Equal(transfer.Number, transferOut.ReferenceNumber);
        Assert.Equal(transfer.Number, transferIn.ReferenceNumber);

        var departmentRows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemAId && t.WarehouseId == department.Id)
            .ToListAsync();
        var departmentBalance = departmentRows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);

        Assert.Equal(6m, departmentBalance);

        var storedDepartment = await _fixture.DbContext.Warehouses.SingleAsync(w => w.Id == department.Id);
        Assert.Equal(WarehouseType.DepartmentalStore, storedDepartment.Type);
        Assert.True(storedDepartment.IsDepartmentDestination);
    }

    [Fact]
    public async Task Handle_NonExistentSourceWarehouse_FailsValidation()
    {
        var command = new CreateWarehouseTransferCommand(
            Guid.NewGuid(), _destinationWarehouseId, null, [new CreateWarehouseTransferLineInput(_itemAId, 1m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.InvalidSourceWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentDestinationWarehouse_FailsValidation()
    {
        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, Guid.NewGuid(), null, [new CreateWarehouseTransferLineInput(_itemAId, 1m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.InvalidDestinationWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentItem_FailsValidation()
    {
        var command = new CreateWarehouseTransferCommand(
            _sourceWarehouseId, _destinationWarehouseId, null, [new CreateWarehouseTransferLineInput(Guid.NewGuid(), 1m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseTransfer.InvalidItem", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
