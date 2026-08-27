using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrderLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class UpdatePurchaseOrderLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _cartonItemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public UpdatePurchaseOrderLineCommandHandlerTests()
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

    private UpdatePurchaseOrderLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PurchaseOrder CreatePurchaseOrder(PurchaseOrderStatus status, Guid? itemId = null)
    {
        var po = PurchaseOrder.Create("PO-1", _supplierId, _warehouseId);
        po.AddLine(itemId ?? _itemId, 5m);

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
    public async Task Handle_DraftOrder_UpdatesLine()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, lineId, OrderedQuantity: 20m, BonusQuantity: 2m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        var line = updated.Lines.First(l => l.Id == lineId);
        Assert.Equal(20m, line.OrderedQuantity);
        Assert.Equal(2m, line.BonusQuantity);
    }

    [Fact]
    public async Task Handle_QuantityInCartons_ConvertsUsingItemFactor()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft, _cartonItemId);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, lineId, OrderedQuantityInCartons: 3m), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        Assert.Equal(72m, updated.Lines.First(l => l.Id == lineId).OrderedQuantity);
    }

    [Fact]
    public async Task Handle_QuantityInCartons_WhenItemHasNoConversionFactor_FailsValidation()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, lineId, OrderedQuantityInCartons: 2m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NoCartonConversion", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SubmittedOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Submitted);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, lineId, OrderedQuantity: 20m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CancelledOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Cancelled);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, lineId, OrderedQuantity: 20m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(Guid.NewGuid(), Guid.NewGuid(), OrderedQuantity: 20m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentLine_FailsNotFound()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderLineCommand(po.Id, Guid.NewGuid(), OrderedQuantity: 20m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.LineNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
