using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.QualityInspections;
using GreenLand.Application.Features.Inventory.Quarantine;
using GreenLand.Application.Features.Inventory.SupplierReturns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.QualityInspections;

/// <summary>
/// Covers the spec's "Rejected Quality" path end to end: receive, hold pending inspection, reject
/// part or all of it, confirm the rejected quantity never becomes available, and send it back.
/// </summary>
public class RecordQualityInspectionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _purchaseOrderLineId;

    private static readonly Guid ReceiverUserId = Guid.NewGuid();
    private static readonly Guid InspectorUserId = Guid.NewGuid();

    public RecordQualityInspectionCommandHandlerTests()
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
        _supplierId = supplier.Id;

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

    private async Task<Guid> ReceiveAsync(decimal quantity)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = ReceiverUserId });

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-001", [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, quantity)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private RecordQualityInspectionCommandHandler InspectionHandler(Guid? inspectorUserId = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = inspectorUserId ?? InspectorUserId });

    private async Task<Guid> ReceiptLineIdAsync(Guid goodsReceiptId) =>
        await _fixture.DbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == goodsReceiptId)
            .Select(l => l.Id)
            .FirstAsync();

    private async Task<decimal> BalanceAsync(StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    [Fact]
    public async Task Handle_FullAcceptance_MovesStockFromPendingInspectionToAvailable()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        Assert.Equal(10m, await BalanceAsync(StockStatus.PendingInspection));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        var result = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, AcceptedQuantity: 10m, RejectedQuantity: 0m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking().FirstAsync(g => g.Id == receiptId);
        Assert.Equal(GoodsReceiptStatus.Inspected, receipt.Status);
    }

    [Fact]
    public async Task Handle_FullRejection_NeverBecomesAvailable()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var result = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, AcceptedQuantity: 0m, RejectedQuantity: 10m,
                    Disposition: RejectedMaterialDisposition.SupplierReturn),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Rejected));
    }

    [Fact]
    public async Task Handle_PartialRejectionWithoutDisposition_QuarantinesTheRejectedPortion()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var result = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, AcceptedQuantity: 7m, RejectedQuantity: 3m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(3m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));
    }

    [Fact]
    public async Task Handle_MissingQuantity_IsWrittenOffRatherThanMoved()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var result = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, AcceptedQuantity: 8m, RejectedQuantity: 0m, MissingQuantity: 2m),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Rejected));
    }

    [Fact]
    public async Task Handle_InspectorIsTheReceiver_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var result = await InspectionHandler(ReceiverUserId).Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 10m, 0m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("QualityInspection.InspectorIsReceiver", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SameBatchInspectedTwice_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var first = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 10m, 0m)]),
            CancellationToken.None);
        Assert.True(first.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var second = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 10m, 0m)]),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("QualityInspection.AlreadyInspected", second.FirstError.Code);
    }

    [Fact]
    public async Task Handle_QuantitiesThatDoNotAddUp_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var result = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, AcceptedQuantity: 6m, RejectedQuantity: 2m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("QualityInspection.InvalidLine", result.FirstError.Code);
    }

    [Fact]
    public async Task ReleaseQuarantine_PutsHeldStockBackIntoAvailability()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 7m, 3m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var releaseHandler = new ReleaseQuarantinedStockCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = InspectorUserId });

        var result = await releaseHandler.Handle(
            new ReleaseQuarantinedStockCommand(_itemId, _warehouseId, 3m, FromStatus: StockStatus.Quarantine),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task ReleaseQuarantine_MoreThanIsHeld_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 7m, 3m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var releaseHandler = new ReleaseQuarantinedStockCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = InspectorUserId });

        var result = await releaseHandler.Handle(
            new ReleaseQuarantinedStockCommand(_itemId, _warehouseId, 5m, FromStatus: StockStatus.Quarantine),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("QuarantineRelease.InsufficientHeldStock", result.FirstError.Code);
    }

    [Fact]
    public async Task SupplierReturn_ShipsRejectedStockAndPreservesLinkage()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var inspectionResult = await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, AcceptedQuantity: 6m, RejectedQuantity: 4m,
                    Disposition: RejectedMaterialDisposition.SupplierReturn),
            ]),
            CancellationToken.None);
        Assert.True(inspectionResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var createHandler = new CreateSupplierReturnCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

        var created = await createHandler.Handle(
            new CreateSupplierReturnCommand(
                _supplierId, _warehouseId, SupplierReturnReason.QualityRejection,
                [new CreateSupplierReturnLineInput(_itemId, 4m, StockStatus.Rejected)],
                SourceGoodsReceiptId: receiptId,
                PurchaseOrderId: _purchaseOrderId,
                QualityInspectionId: inspectionResult.Value),
            CancellationToken.None);

        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var completeHandler = new CompleteSupplierReturnCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = InspectorUserId });

        var completed = await completeHandler.Handle(new CompleteSupplierReturnCommand(created.Value), CancellationToken.None);

        Assert.True(completed.IsSuccess);
        Assert.Equal(0m, await BalanceAsync(StockStatus.Rejected));
        Assert.Equal(6m, await BalanceAsync(StockStatus.Available));

        var supplierReturn = await _fixture.DbContext.SupplierReturns.AsNoTracking().FirstAsync(r => r.Id == created.Value);
        Assert.Equal(SupplierReturnStatus.Completed, supplierReturn.Status);
        Assert.Equal(receiptId, supplierReturn.SourceGoodsReceiptId);
        Assert.Equal(_purchaseOrderId, supplierReturn.PurchaseOrderId);
        Assert.Equal(inspectionResult.Value, supplierReturn.QualityInspectionId);
    }

    [Fact]
    public async Task SupplierReturn_ForMoreThanIsHeld_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, 6m, 4m, Disposition: RejectedMaterialDisposition.SupplierReturn),
            ]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var createHandler = new CreateSupplierReturnCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

        var created = await createHandler.Handle(
            new CreateSupplierReturnCommand(
                _supplierId, _warehouseId, SupplierReturnReason.QualityRejection,
                [new CreateSupplierReturnLineInput(_itemId, 9m, StockStatus.Rejected)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var completeHandler = new CompleteSupplierReturnCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = InspectorUserId });

        var completed = await completeHandler.Handle(new CompleteSupplierReturnCommand(created.Value), CancellationToken.None);

        Assert.True(completed.IsFailure);
        Assert.Equal("SupplierReturn.InsufficientStock", completed.FirstError.Code);

        // Nothing moved: a return that cannot ship in full does not ship at all.
        Assert.Equal(4m, await BalanceAsync(StockStatus.Rejected));
    }

    [Fact]
    public async Task PendingInspectionWorklist_DropsReceiptsOnceEveryBatchIsCleared()
    {
        var receiptId = await ReceiveAsync(10m);
        var lineId = await ReceiptLineIdAsync(receiptId);

        var worklistHandler = new ListPendingInspectionsQueryHandler(_fixture.DbContext);

        var before = await worklistHandler.Handle(new ListPendingInspectionsQuery(), CancellationToken.None);
        Assert.True(before.IsSuccess);
        Assert.Single(before.Value);
        Assert.Equal(10m, before.Value[0].PendingQuantity);

        await InspectionHandler().Handle(
            new RecordQualityInspectionCommand(receiptId, [new RecordInspectionLineInput(lineId, 10m, 0m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var after = await worklistHandler.Handle(new ListPendingInspectionsQuery(), CancellationToken.None);
        Assert.True(after.IsSuccess);
        Assert.Empty(after.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
