using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class CancelPurchaseOrderCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public CancelPurchaseOrderCommandHandlerTests()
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
    }

    private CancelPurchaseOrderCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PurchaseOrder CreatePurchaseOrder(PurchaseOrderStatus status)
    {
        var po = PurchaseOrder.Create("PO-1", _supplierId, _warehouseId);
        po.AddLine(_itemId, 5m);

        switch (status)
        {
            case PurchaseOrderStatus.Submitted:
                po.Submit();
                break;
            case PurchaseOrderStatus.Approved:
                po.Submit();
                po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
                break;
            case PurchaseOrderStatus.Received:
                po.Submit();
                po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
                po.RecordReceipt(po.Lines.First().Id, 5m);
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
    public async Task Handle_DraftOrder_TransitionsToCancelled()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.FindAsync(po.Id);
        Assert.Equal(PurchaseOrderStatus.Cancelled, updated!.Status);
    }

    [Fact]
    public async Task Handle_SubmittedOrder_TransitionsToCancelled()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Submitted);

        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.FindAsync(po.Id);
        Assert.Equal(PurchaseOrderStatus.Cancelled, updated!.Status);
    }

    [Fact]
    public async Task Handle_ApprovedOrder_TransitionsToCancelled()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Approved);

        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.FindAsync(po.Id);
        Assert.Equal(PurchaseOrderStatus.Cancelled, updated!.Status);
    }

    [Fact]
    public async Task Handle_ReceivedOrder_FailsInvalidTransition()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Received);

        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyCancelled_FailsInvalidTransition()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Cancelled);

        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new CancelPurchaseOrderCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
