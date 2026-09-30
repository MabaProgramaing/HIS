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
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        _purchaseOrderId = po.Id;
        _purchaseOrderLineId = po.Lines.First().Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateGoodsReceiptCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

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

    [Fact]
    public async Task Handle_LotTrackedItem_WithoutLotNumber_FailsValidation()
    {
        var category = ItemCategory.Create("CAT2", "Category 2");
        var uom = UnitOfMeasure.Create("EA2", "Each 2");
        var lotItem = Item.Create("LOTITEM", "Lot Item", category.Id, uom.Id, lotTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(lotItem);

        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();
        var po = PurchaseOrder.Create("PO-2", supplier.Id, warehouse.Id);
        po.AddLine(lotItem.Id, 5m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 5m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.LotNumberRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ExpiryTrackedItem_WithLotNumberAndExpiryDate_Succeeds()
    {
        var category = ItemCategory.Create("CAT3", "Category 3");
        var uom = UnitOfMeasure.Create("EA3", "Each 3");
        var expiryItem = Item.Create("EXPITEM", "Expiry Item", category.Id, uom.Id, expiryTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(expiryItem);

        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();
        var po = PurchaseOrder.Create("PO-3", supplier.Id, warehouse.Id);
        po.AddLine(expiryItem.Id, 5m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 5m, ExpiryDate: new DateOnly(2027, 3, 1))]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_ExpiryTrackedItem_WithoutExpiryDate_FailsValidation()
    {
        var category = ItemCategory.Create("CAT4", "Category 4");
        var uom = UnitOfMeasure.Create("EA4", "Each 4");
        var expiryItem = Item.Create("EXPITEM2", "Expiry Item 2", category.Id, uom.Id, expiryTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(expiryItem);

        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();
        var po = PurchaseOrder.Create("PO-4", supplier.Id, warehouse.Id);
        po.AddLine(expiryItem.Id, 5m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 5m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.ExpiryDateRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_LotAndExpiryTrackedItem_WithBothProvided_PostsTransactionCarryingLotAndExpiry()
    {
        var category = ItemCategory.Create("CAT5", "Category 5");
        var uom = UnitOfMeasure.Create("EA5", "Each 5");
        var item = Item.Create("BOTHITEM", "Both Item", category.Id, uom.Id, lotTrackingRequired: true, expiryTrackingRequired: true);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);

        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();
        var po = PurchaseOrder.Create("PO-5", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 5m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 5m, LotNumber: "LOT-42", ExpiryDate: new DateOnly(2027, 3, 15))]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.InventoryTransactions.FirstAsync(t => t.ItemId == item.Id);
        Assert.Equal("LOT-42", transaction.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 15), transaction.ExpiryDate);
    }

    [Fact]
    public async Task Handle_ReceivingOrderedPlusBonus_Succeeds()
    {
        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();

        var po = PurchaseOrder.Create("PO-BONUS", supplier.Id, warehouse.Id);
        po.AddLine(_itemId, 10m, bonusQuantity: 1m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 11m, BonusQuantity: 1m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updatedPo = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        Assert.Equal(PurchaseOrderStatus.Received, updatedPo.Status);
        Assert.Equal(11m, updatedPo.Lines.First().ReceivedQuantity);
    }

    [Fact]
    public async Task Handle_ReceivingMoreThanOrderedPlusBonus_FailsOverReceipt()
    {
        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();

        var po = PurchaseOrder.Create("PO-BONUS2", supplier.Id, warehouse.Id);
        po.AddLine(_itemId, 10m, bonusQuantity: 1m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, 12m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.OverReceipt", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_LineWithQuantityInCartons_ConvertsUsingItemFactor()
    {
        var category = await _fixture.DbContext.ItemCategories.FirstAsync();
        var uom = await _fixture.DbContext.UnitsOfMeasure.FirstAsync();
        var supplier = await _fixture.DbContext.Suppliers.FirstAsync();
        var warehouse = await _fixture.DbContext.Warehouses.FirstAsync();

        var item = Item.Create("ITEM-CTN", "Cartoned Item", category.Id, uom.Id, unitsPerCarton: 24m);
        _fixture.DbContext.Items.Add(item);

        var po = PurchaseOrder.Create("PO-CTN", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 48m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(po.Id, null, [new CreateGoodsReceiptLineInput(lineId, QuantityInCartons: 2m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updatedPo = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).FirstAsync(p => p.Id == po.Id);
        Assert.Equal(48m, updatedPo.Lines.First().ReceivedQuantity);

        var balance = await new GetStockBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetStockBalanceQuery(item.Id, warehouse.Id), CancellationToken.None);
        Assert.Equal(48m, balance.Value.QuantityOnHand);
    }

    [Fact]
    public async Task Handle_LineWithQuantityInCartons_WhenItemHasNoConversionFactor_FailsValidation()
    {
        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, null, [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, QuantityInCartons: 2m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.NoCartonConversion", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task Handle_ReceivedStock_LandsInPendingInspectionNotAvailable()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-PI", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 10m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .SingleAsync(t => t.Type == InventoryTransactionType.Receipt);

        Assert.Equal(StockStatus.PendingInspection, transaction.StockStatus);

        var available = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(0m, available);

        var pending = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.StockStatus == StockStatus.PendingInspection)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(10m, pending);
    }

    [Fact]
    public async Task Handle_MultipleBatchesOnOneLine_PostsOnePerBatchAndClosesTheLine()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-SPLIT",
            [
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 4m, LotNumber: "LOT-A", ExpiryDate: new DateOnly(2027, 1, 31)),
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 6m, LotNumber: "LOT-B", ExpiryDate: new DateOnly(2027, 7, 31)),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transactions = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Receipt)
            .ToListAsync();

        Assert.Equal(2, transactions.Count);
        Assert.Equal(10m, transactions.Sum(t => t.Quantity));
        Assert.Equal(["LOT-A", "LOT-B"], transactions.OrderBy(t => t.LotNumber).Select(t => t.LotNumber));

        // Two lots against one ordered line together close it out: nothing is still owed.
        var po = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == _purchaseOrderId);

        Assert.Equal(0m, po.TotalOpenQuantity);
        Assert.Equal(PurchaseOrderStatus.Received, po.Status);
    }

    [Fact]
    public async Task Handle_PartialReceiptAcrossTwoDeliveries_TracksOpenQuantity()
    {
        var first = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-1", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 4m)]),
            CancellationToken.None);

        Assert.True(first.IsSuccess);

        var afterFirst = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == _purchaseOrderId);

        Assert.Equal(6m, afterFirst.TotalOpenQuantity);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, afterFirst.Status);

        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-2", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 6m)]),
            CancellationToken.None);

        Assert.True(second.IsSuccess);

        var afterSecond = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == _purchaseOrderId);

        Assert.Equal(0m, afterSecond.TotalOpenQuantity);
        Assert.Equal(PurchaseOrderStatus.Received, afterSecond.Status);
    }

    [Fact]
    public async Task Handle_BatchesExceedingTheOrderedQuantity_IsRejected()
    {
        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-OVER",
            [
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 6m, LotNumber: "LOT-A"),
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 6m, LotNumber: "LOT-B"),
            ]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.OverReceipt", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SameLotTwiceOnOneLine_IsRejected()
    {
        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-DUP",
            [
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 4m, LotNumber: "LOT-A"),
                new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 5m, LotNumber: "lot-a"),
            ]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.DuplicateBatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithDiscrepancy_RecordsItAgainstTheReceipt()
    {
        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(
                _purchaseOrderId, "DN-DISC", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 8m)],
                Discrepancies:
                [
                    new CreateGoodsReceiptDiscrepancyInput(
                        ReceiptDiscrepancyType.ShortQuantity, "Two units short.", LineIndex: 0,
                        ExpectedQuantity: 10m, ActualQuantity: 8m),
                ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking()
            .Include(g => g.Discrepancies)
            .FirstAsync(g => g.Id == result.Value);

        var discrepancy = Assert.Single(receipt.Discrepancies);
        Assert.Equal(ReceiptDiscrepancyType.ShortQuantity, discrepancy.Type);
        Assert.Equal(ReceiptDiscrepancyResolution.Pending, discrepancy.Resolution);
        Assert.NotNull(discrepancy.GoodsReceiptLineId);
    }

    [Fact]
    public async Task Handle_CapturesHeaderConditionAndEvidence()
    {
        var result = await CreateHandler().Handle(
            new CreateGoodsReceiptCommand(
                _purchaseOrderId, "DN-COND", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, 10m)],
                DeliveryNoteNumber: "DN-9911",
                InvoiceReference: "INV-4471",
                PackageCondition: PackageCondition.MinorDamage,
                PackageConditionNote: "Corner crushed.",
                RecordedTemperatureCelsius: 9.4m,
                ColdChainIntact: false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking().FirstAsync(g => g.Id == result.Value);

        Assert.Equal("DN-9911", receipt.DeliveryNoteNumber);
        Assert.Equal("INV-4471", receipt.InvoiceReference);
        Assert.Equal(PackageCondition.MinorDamage, receipt.PackageCondition);
        Assert.Equal(9.4m, receipt.RecordedTemperatureCelsius);
        Assert.False(receipt.ColdChainIntact);
        Assert.Equal(_warehouseId, receipt.WarehouseId);
        Assert.Equal(GoodsReceiptStatus.PendingInspection, receipt.Status);
    }
}
