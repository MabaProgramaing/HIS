using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class UpdatePurchaseOrderCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;
    private readonly Guid _otherSupplierId;
    private readonly Guid _otherWarehouseId;

    public UpdatePurchaseOrderCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        var supplier = Supplier.Create("SUP1", "Supplier One");
        var otherSupplier = Supplier.Create("SUP2", "Supplier Two");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.AddRange(warehouse, otherWarehouse);
        _fixture.DbContext.Suppliers.AddRange(supplier, otherSupplier);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;
        _otherSupplierId = otherSupplier.Id;
        _otherWarehouseId = otherWarehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdatePurchaseOrderCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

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
    public async Task Handle_DraftOrder_UpdatesHeader()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(po.Id, _otherSupplierId, _otherWarehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.FindAsync(po.Id);
        Assert.Equal(_otherSupplierId, updated!.SupplierId);
        Assert.Equal(_otherWarehouseId, updated.WarehouseId);
    }

    [Fact]
    public async Task Handle_SubmittedOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Submitted);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(po.Id, _otherSupplierId, _otherWarehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CancelledOrder_FailsNotDraft()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Cancelled);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(po.Id, _otherSupplierId, _otherWarehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(Guid.NewGuid(), _supplierId, _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentSupplier_FailsValidation()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(po.Id, Guid.NewGuid(), _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidSupplier", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentWarehouse_FailsValidation()
    {
        var po = CreatePurchaseOrder(PurchaseOrderStatus.Draft);

        var result = await CreateHandler().Handle(
            new UpdatePurchaseOrderCommand(po.Id, _supplierId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidWarehouse", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
