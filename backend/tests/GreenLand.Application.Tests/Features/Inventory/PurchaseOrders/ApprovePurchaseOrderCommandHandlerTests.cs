using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class ApprovePurchaseOrderCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public ApprovePurchaseOrderCommandHandlerTests()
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

    // The approver is assigned from the caller since HIS-180, so the handler needs one; which user it is
    // does not matter to these tests, and ApprovalAttributionTests is where that is asserted.
    private ApprovePurchaseOrderCommandHandler CreateHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private PurchaseOrder CreateSubmittedPurchaseOrder(string number = "PO-1")
    {
        var po = PurchaseOrder.Create(number, _supplierId, _warehouseId);
        po.AddLine(_itemId, 5m);
        po.Submit();
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return po;
    }

    private PurchaseOrder CreateDraftPurchaseOrder(string number = "PO-2")
    {
        var po = PurchaseOrder.Create(number, _supplierId, _warehouseId);
        po.AddLine(_itemId, 5m);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return po;
    }

    [Fact]
    public async Task Handle_SubmittedOrder_TransitionsToApproved()
    {
        var po = CreateSubmittedPurchaseOrder();

        var result = await CreateHandler().Handle(new ApprovePurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.PurchaseOrders.FindAsync(po.Id);
        Assert.Equal(PurchaseOrderStatus.Approved, updated!.Status);
    }

    [Fact]
    public async Task Handle_NonExistentOrder_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new ApprovePurchaseOrderCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DraftOrder_FailsInvalidTransition()
    {
        var po = CreateDraftPurchaseOrder();

        var result = await CreateHandler().Handle(new ApprovePurchaseOrderCommand(po.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
