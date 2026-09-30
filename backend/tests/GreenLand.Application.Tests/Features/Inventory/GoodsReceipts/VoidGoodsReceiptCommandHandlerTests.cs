using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.QualityInspections;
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
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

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

    private async Task<Guid> CreateCostedReceiptAsync(decimal quantity, decimal unitCost)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(
                _purchaseOrderId, "DN-COSTED",
                [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, quantity, UnitCost: unitCost)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    /// <summary>
    /// The general ledger accrued exactly what the receipt added, so the void has to take back exactly
    /// that -- not whatever the running average has since become. Otherwise a void leaves a residual in
    /// goods-received-not-invoiced.
    /// </summary>
    [Fact]
    public async Task Handle_ReceiptAtADifferentPriceFromTheAverage_IsTakenBackAtItsOwnCost()
    {
        await CreateCostedReceiptAsync(5m, 2m);
        var second = await CreateCostedReceiptAsync(5m, 6m);   // average is now 4, this receipt cost 6

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(second), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reversal = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.Type == InventoryTransactionType.Issue && t.ItemId == _itemId);

        Assert.Equal(6m, reversal.UnitCost);
        Assert.Equal(30m, reversal.TotalCost);
        Assert.Equal(CostMethod.ReceiptCost, reversal.CostMethod);
        Assert.Equal(InventoryReasonCodes.GoodsReceiptVoid, reversal.ReasonCode);

        // What is left is exactly the first receipt: 5 units at 2.
        var state = await _fixture.DbContext.ItemCostStates.SingleAsync(c => c.ItemId == _itemId);
        Assert.Equal(10m, state.TotalValue);
        Assert.Equal(5m, state.QuantityOnHand);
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

    // ---- Voiding after inspection -----------------------------------------------------------------
    //
    // Inspection moves the receipt's stock out of PendingInspection into Available and Rejected. A
    // void has to take each unit back out of the bucket it is actually in -- and refuse when some of
    // it has already left, because the alternative is a negative bucket that balances the books by
    // inventing stock.

    private async Task<Guid> InspectAsync(Guid receiptId, decimal accepted, decimal rejected, decimal missing = 0m)
    {
        var lineId = await _fixture.DbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == receiptId)
            .Select(l => l.Id)
            .SingleAsync();

        var handler = new RecordQualityInspectionCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() });

        var result = await handler.Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, AcceptedQuantity: accepted, RejectedQuantity: rejected, MissingQuantity: missing),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<decimal> BalanceAsync(StockStatus status)
    {
        var rows = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == _itemId && t.WarehouseId == _warehouseId && t.StockStatus == status)
            .Select(t => new { t.Type, t.Quantity })
            .ToListAsync();

        return rows.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
    }

    [Fact]
    public async Task Handle_InspectedReceiptWithEverythingOnHand_ReversesEveryBucketAndTheInspection()
    {
        var receiptId = await CreateReceiptAsync(10m);
        var inspectionId = await InspectAsync(receiptId, accepted: 7m, rejected: 3m);

        // A rejection with a Pending disposition is held in Quarantine, not Rejected -- it may yet come
        // back. The void has to read where the units actually landed, not assume.
        Assert.Equal(7m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(3m, await BalanceAsync(StockStatus.Quarantine));

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking().FirstAsync(g => g.Id == receiptId);
        Assert.Equal(GoodsReceiptStatus.Voided, receipt.Status);

        var inspection = await _fixture.DbContext.QualityInspections.AsNoTracking().FirstAsync(q => q.Id == inspectionId);
        Assert.Equal(QualityInspectionStatus.Reversed, inspection.Status);

        // The supplier still owes the ten: a voided receipt never happened.
        var poLine = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == _purchaseOrderId)
            .SelectMany(p => p.Lines)
            .SingleAsync();
        Assert.Equal(0m, poLine.ReceivedQuantity);

        // One reversing leg per bucket, both against the receipt's number.
        var reversals = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ReasonCode == "GOODS_RECEIPT_VOID")
            .ToListAsync();

        Assert.Equal(2, reversals.Count);
        Assert.Contains(reversals, t => t.StockStatus == StockStatus.Available && t.Quantity == 7m);
        Assert.Contains(reversals, t => t.StockStatus == StockStatus.Quarantine && t.Quantity == 3m);
    }

    /// <summary>
    /// The case the old rule refused on status alone. Now it is refused for the actual reason and
    /// says which item, which bucket, and by how much.
    /// </summary>
    [Fact]
    public async Task Handle_InspectedReceiptWithAcceptedStockAlreadyIssued_RefusedNamingTheShortfall()
    {
        var receiptId = await CreateReceiptAsync(10m);
        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        // Four of the ten accepted units go to a ward before anyone tries to void.
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 4m, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(issue, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.NotVoidable", result.FirstError.Code);
        Assert.Matches(@"ITEM1 \(Available\): reversing 10(\.0+)?, only 6(\.0+)? on hand", result.FirstError.Message);

        // Nothing moved and nothing changed status.
        Assert.Equal(6m, await BalanceAsync(StockStatus.Available));

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking().FirstAsync(g => g.Id == receiptId);
        Assert.Equal(GoodsReceiptStatus.Inspected, receipt.Status);
    }

    /// <summary>
    /// Missing quantity never entered stock, so there is nothing of it to reverse -- a void that tried
    /// to issue it back out would be the shortfall it is meant to prevent.
    /// </summary>
    [Fact]
    public async Task Handle_InspectedReceiptWithMissingQuantity_ReversesOnlyWhatArrived()
    {
        var receiptId = await CreateReceiptAsync(10m);
        await InspectAsync(receiptId, accepted: 8m, rejected: 0m, missing: 2m);

        Assert.Equal(8m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));

        var result = await CreateHandler().Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));
    }

    public void Dispose() => _fixture.Dispose();
}
