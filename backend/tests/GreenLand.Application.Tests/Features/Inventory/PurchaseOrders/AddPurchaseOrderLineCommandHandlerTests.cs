using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.AddPurchaseOrderLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class AddPurchaseOrderLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _cartonItemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public AddPurchaseOrderLineCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var cartonItem = Item.Create("ITEM-CTN", "Cartoned Item", category.Id, uom.Id, unitsPerCarton: 24m);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(item, cartonItem);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _cartonItemId = cartonItem.Id;
        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AddPurchaseOrderLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PurchaseOrder CreatePurchaseOrder(PurchaseOrderStatus status)
    {
        var po = PurchaseOrder.Create("PO-1", _supplierId, _warehouseId);
        po.AddLine(_itemId, 5m);

        switch (status)
        {
            case PurchaseOrderStatus.Submitted:
                po.Submit();
                break;
            case PurchaseOrderStatus.Cancelled:
                po.Cancel();
                break;
        }

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return po;
    }

    [Fact]
    public async Task Handle_DraftOrder_AddsLine()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, _itemId, OrderedQuantity: 3m), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        Assert.Equal(2, updated.Lines.Count);
    }

    [Fact]
    public async Task Handle_QuantityInCartons_ConvertsUsingItemFactor()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, _cartonItemId, OrderedQuantityInCartons: 2m), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        var newLine = updated.Lines.First(l => l.ItemId == _cartonItemId);
        Assert.Equal(48m, newLine.OrderedQuantity);
    }

    [Fact]
    public async Task Handle_QuantityInCartons_WhenItemHasNoConversionFactor_FailsValidation()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, _itemId, OrderedQuantityInCartons: 2m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NoCartonConversion", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SubmittedOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Submitted);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, _itemId, OrderedQuantity: 3m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CancelledOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Cancelled);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, _itemId, OrderedQuantity: 3m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(Guid.NewGuid(), _itemId, OrderedQuantity: 3m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentItem_FailsValidation()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new AddPurchaseOrderLineCommand(po.Id, Guid.NewGuid(), OrderedQuantity: 3m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidItem", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
