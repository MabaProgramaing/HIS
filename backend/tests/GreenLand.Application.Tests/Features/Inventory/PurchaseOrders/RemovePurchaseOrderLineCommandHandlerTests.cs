using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.RemovePurchaseOrderLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class RemovePurchaseOrderLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public RemovePurchaseOrderLineCommandHandlerTests()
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

    private RemovePurchaseOrderLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PurchaseOrder CreatePurchaseOrder(PurchaseOrderStatus status)
    {
        var po = PurchaseOrder.Create("PO-1", _supplierId, _warehouseId);
        po.AddLine(_itemId, 5m);
        po.AddLine(_itemId, 3m);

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
    public async Task Handle_DraftOrder_RemovesLine()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(new RemovePurchaseOrderLineCommand(po.Id, lineId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        Assert.Single(updated.Lines);
        Assert.DoesNotContain(updated.Lines, l => l.Id == lineId);
    }

    [Fact]
    public async Task Handle_SubmittedOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Submitted);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(new RemovePurchaseOrderLineCommand(po.Id, lineId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CancelledOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Cancelled);
        var lineId = po.Lines.First().Id;

        var result = await CreateHandler().Handle(new RemovePurchaseOrderLineCommand(po.Id, lineId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(
            new RemovePurchaseOrderLineCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentLine_FailsNotFound()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new RemovePurchaseOrderLineCommand(po.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.LineNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
