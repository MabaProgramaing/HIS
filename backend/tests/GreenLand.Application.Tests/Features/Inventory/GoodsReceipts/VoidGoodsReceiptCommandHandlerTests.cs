using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.GoodsReceipts;

public class VoidGoodsReceiptCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _purchaseOrderLineId;

    public VoidGoodsReceiptCommandHandlerTests()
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

    private async Task<Guid> CreateReceiptAsync(decimal quantity)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-001", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, quantity)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private VoidGoodsReceiptCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

    [Fact]
    public async Task Handle_PostedReceipt_ReversesLedgerAndVoidsReceipt()
    {
        var receiptId = await CreateReceiptAsync(10m);

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(_itemId, _warehouseId), CancellationToken.None);
        Assert.Equal(0m, balance.Value.QuantityOnHand);

        var receipt = await _fixture.DbContext.GoodsReceipts.FirstAsync(g => g.Id == receiptId);
        Assert.Equal(GoodsReceiptStatus.Voided, receipt.Status);

        var reversal = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.Issue && t.ItemId == _itemId);
        Assert.Equal(10m, reversal.Quantity);
    }

    [Fact]
    public async Task Handle_AlreadyVoidedReceipt_Rejected()
    {
        var receiptId = await CreateReceiptAsync(10m);

        var firstVoid = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);
        Assert.True(firstVoid.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var secondVoid = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(secondVoid.IsFailure);
        Assert.Equal("GoodsReceipt.NotVoidable", secondVoid.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WouldDriveBalanceNegative_Rejected()
    {
        var receiptId = await CreateReceiptAsync(10m);

        // Issue 8 of the 10 received units elsewhere before attempting the void -- only 2 remain
        // on hand, so reversing the full 10-unit receipt would drive the balance to -8. Received
        // stock sits in PendingInspection, so the issue has to come out of that bucket to be the
        // same-bucket shortfall the void check is looking for.
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 8m,
            stockStatus: StockStatus.PendingInspection);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(issue, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.VoidWouldGoNegative", result.FirstError.Code);

        var receipt = await _fixture.DbContext.GoodsReceipts.FirstAsync(g => g.Id == receiptId);
        Assert.Equal(GoodsReceiptStatus.PendingInspection, receipt.Status);
    }

    [Fact]
    public async Task Handle_NonExistentReceipt_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
