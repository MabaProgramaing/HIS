using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.GoodsReceipts;

public class CreateGoodsReceiptCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private Guid _purchaseOrderId;
    private Guid _purchaseOrderLineId;

    public CreateGoodsReceiptCommandHandlerTests()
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
        _warehouseId = warehouse.Id;

        var po = PurchaseOrder.Create("PO-1", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 10m);
        po.Submit();
        po.Approve();

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        _purchaseOrderId = po.Id;
        _purchaseOrderLineId = po.Lines.First().Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateGoodsReceiptCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock);

    [Fact]
    public async Task Handle_FullReceipt_PostsReceiptTransactionAndCompletesPurchaseOrder()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-001", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 10m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);
        Assert.Equal(10m, balance.Value.QuantityOnHand);

        var po = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == _purchaseOrderId);
        Assert.Equal(PurchaseOrderStatus.Received, po.Status);
        Assert.Equal(10m, po.Lines.First().ReceivedQuantity);
    }

    [Fact]
    public async Task Handle_PartialReceipt_LeavesPurchaseOrderPartiallyReceived()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 4m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);
        Assert.Equal(4m, balance.Value.QuantityOnHand);

        var po = await _fixture.DbContext.PurchaseOrders.FirstAsync(p => p.Id == _purchaseOrderId);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, po.Status);
    }

    [Fact]
    public async Task Handle_TwoPartialReceiptsAcrossSeparateRequests_AccumulateCorrectly()
    {
        var handler = CreateHandler();

        await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 4m)]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 6m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);
        Assert.Equal(10m, balance.Value.QuantityOnHand);

        var po = await _fixture.DbContext.PurchaseOrders.FirstAsync(p => p.Id == _purchaseOrderId);
        Assert.Equal(PurchaseOrderStatus.Received, po.Status);
    }

    [Fact]
    public async Task Handle_OverReceipt_FailsAndPostsNoTransaction()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 11m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.OverReceipt", result.FirstError.Code);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);
        Assert.Equal(0m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_LineNotBelongingToPurchaseOrder_Fails()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(Guid.NewGuid(), 1m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.InvalidLine", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPurchaseOrder_FailsNotFound()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(Guid.NewGuid(), null, [new CreateGoodsReceiptLineInput(Guid.NewGuid(), 1m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.PurchaseOrderNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
