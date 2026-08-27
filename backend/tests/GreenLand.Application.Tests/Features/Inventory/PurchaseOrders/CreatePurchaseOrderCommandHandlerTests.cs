using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class CreatePurchaseOrderCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public CreatePurchaseOrderCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePurchaseOrderCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private CreatePurchaseOrderCommand ValidCommand() => new(
        _supplierId, _warehouseId, [new CreatePurchaseOrderLineInput(_itemId, 10m)]);

    [Fact]
    public async Task Handle_ValidCommandWithLines_CreatesPurchaseOrderWithLines()
    {
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var po = await _fixture.DbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == result.Value);

        Assert.Equal(_supplierId, po.SupplierId);
        Assert.Equal(_warehouseId, po.WarehouseId);
        Assert.Equal(PurchaseOrderStatus.Draft, po.Status);
        Assert.Single(po.Lines);
        Assert.Equal(_itemId, po.Lines.First().ItemId);
        Assert.Equal(10m, po.Lines.First().OrderedQuantity);
        Assert.False(string.IsNullOrWhiteSpace(po.Number));
    }

    [Fact]
    public async Task Handle_ValidCommand_GeneratesSequentialNumberInPrefixedFormat()
    {
        var firstResult = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        var secondResult = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        var year = _fixture.DocumentNumberClock.UtcNow.Year;
        var first = await _fixture.DbContext.PurchaseOrders.FirstAsync(p => p.Id == firstResult.Value);
        var second = await _fixture.DbContext.PurchaseOrders.FirstAsync(p => p.Id == secondResult.Value);

        Assert.Equal($"PO-{year}-000001", first.Number);
        Assert.Equal($"PO-{year}-000002", second.Number);
    }

    [Fact]
    public async Task Handle_NonExistentSupplier_FailsValidation()
    {
        var command = new CreatePurchaseOrderCommand(
            Guid.NewGuid(), _warehouseId, [new CreatePurchaseOrderLineInput(_itemId, 10m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidSupplier", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentWarehouse_FailsValidation()
    {
        var command = new CreatePurchaseOrderCommand(
            _supplierId, Guid.NewGuid(), [new CreatePurchaseOrderLineInput(_itemId, 10m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentItemInLine_FailsValidation()
    {
        var command = new CreatePurchaseOrderCommand(
            _supplierId, _warehouseId, [new CreatePurchaseOrderLineInput(Guid.NewGuid(), 10m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_LineWithBonusQuantity_Persists()
    {
        var command = new CreatePurchaseOrderCommand(
            _supplierId, _warehouseId, [new CreatePurchaseOrderLineInput(_itemId, OrderedQuantity: 10m, BonusQuantity: 1m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var po = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(1m, po.Lines.First().BonusQuantity);
    }

    [Fact]
    public async Task Handle_LineWithQuantityInCartons_ConvertsUsingItemFactor()
    {
        var item = Item.Create("ITEM-CTN", "Cartoned Item", _fixture.DbContext.ItemCategories.First().Id, _fixture.DbContext.UnitsOfMeasure.First().Id, unitsPerCarton: 24m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreatePurchaseOrderCommand(
            _supplierId, _warehouseId, [new CreatePurchaseOrderLineInput(item.Id, OrderedQuantityInCartons: 2m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var po = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(48m, po.Lines.First().OrderedQuantity);
    }

    [Fact]
    public async Task Handle_LineWithQuantityInCartons_WhenItemHasNoConversionFactor_FailsValidation()
    {
        var command = new CreatePurchaseOrderCommand(
            _supplierId, _warehouseId, [new CreatePurchaseOrderLineInput(_itemId, OrderedQuantityInCartons: 2m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NoCartonConversion", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
