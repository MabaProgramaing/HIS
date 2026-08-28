using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.QualityInspections;
using GreenLand.Application.Features.Inventory.ThreeWayMatch;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.ThreeWayMatch;

/// <summary>
/// The spec's three-way match acceptance criterion: the comparison must expose quantity and price
/// variances, measured against what inspection accepted rather than what merely arrived.
/// </summary>
public class ThreeWayMatchTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();

    private readonly Guid _itemId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _purchaseOrderLineId;

    private static readonly Guid ReceiverUserId = Guid.NewGuid();
    private static readonly Guid InspectorUserId = Guid.NewGuid();

    public ThreeWayMatchTests()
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

        var po = PurchaseOrder.Create("PO-1", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 10m, unitCost: 10m);
        po.Submit();
        po.Approve();

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        _purchaseOrderId = po.Id;
        _purchaseOrderLineId = po.Lines.First().Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> ReceiveAsync(decimal quantity, decimal unitCost = 10m)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = ReceiverUserId });

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(_purchaseOrderId, "DN-001",
                [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, quantity, UnitCost: unitCost)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task InspectAsync(Guid receiptId, decimal accepted, decimal rejected)
    {
        var lineId = await _fixture.DbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == receiptId)
            .Select(l => l.Id)
            .FirstAsync();

        var handler = new RecordQualityInspectionCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = InspectorUserId });

        var result = await handler.Handle(
            new RecordQualityInspectionCommand(receiptId,
            [
                new RecordInspectionLineInput(lineId, accepted, rejected,
                    Disposition: rejected > 0 ? RejectedMaterialDisposition.SupplierReturn : RejectedMaterialDisposition.Pending),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<GreenLand.Application.Common.Models.Result<ThreeWayMatchDto>> MatchAsync() =>
        new GetThreeWayMatchQueryHandler(_fixture.DbContext).Handle(
            new GetThreeWayMatchQuery(_purchaseOrderId), CancellationToken.None);

    private CaptureInvoiceReferenceCommandHandler CaptureHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Match_ComparesInvoiceAgainstAcceptedNotReceived()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 8m, rejected: 2m);

        var match = await MatchAsync();

        Assert.True(match.IsSuccess);
        Assert.Equal(10m, match.Value.TotalOrderedQuantity);
        Assert.Equal(10m, match.Value.TotalReceivedQuantity);

        // Two units failed inspection: they arrived, but they are not claimable.
        Assert.Equal(8m, match.Value.TotalAcceptedQuantity);
        Assert.Equal(80m, match.Value.TotalAcceptedAmount);
    }

    [Fact]
    public async Task Match_UninspectedReceipt_ContributesNoAcceptedQuantity()
    {
        await ReceiveAsync(10m);

        var match = await MatchAsync();

        Assert.True(match.IsSuccess);
        Assert.Equal(10m, match.Value.TotalReceivedQuantity);
        Assert.Equal(0m, match.Value.TotalAcceptedQuantity);
    }

    [Fact]
    public async Task CaptureInvoice_MatchingTheAcceptedQuantity_IsMatched()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        var result = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(_purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 10m, 100m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reference = await _fixture.DbContext.PurchaseInvoiceReferences.AsNoTracking().FirstAsync(r => r.Id == result.Value);
        Assert.Equal(InvoiceMatchStatus.Matched, reference.MatchStatus);
    }

    [Fact]
    public async Task CaptureInvoice_BilledForRejectedGoods_FlagsVariance()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 8m, rejected: 2m);

        // The supplier invoiced the full delivery even though two units were rejected.
        var result = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(_purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 10m, 100m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reference = await _fixture.DbContext.PurchaseInvoiceReferences.AsNoTracking().FirstAsync(r => r.Id == result.Value);
        Assert.Equal(InvoiceMatchStatus.VarianceBoth, reference.MatchStatus);

        var match = await MatchAsync();
        Assert.True(match.Value.HasVariance);
        Assert.Equal(2m, match.Value.QuantityVariance);
        Assert.Equal(20m, match.Value.AmountVariance);
    }

    [Fact]
    public async Task CaptureInvoice_WithinTolerance_IsMatched()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        var result = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(
                _purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 10m, 102m,
                QuantityTolerance: 0.05m, PriceTolerance: 0.05m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reference = await _fixture.DbContext.PurchaseInvoiceReferences.AsNoTracking().FirstAsync(r => r.Id == result.Value);
        Assert.Equal(InvoiceMatchStatus.Matched, reference.MatchStatus);
    }

    [Fact]
    public async Task CaptureInvoice_SameInvoiceTwice_IsRejected()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        var first = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(_purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 10m, 100m),
            CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(_purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 10m, 100m),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("InvoiceReference.Duplicate", second.FirstError.Code);
    }

    [Fact]
    public async Task Worklist_ListsOnlyFullyInspectedOrders()
    {
        var handler = new GetMatchingWorklistQueryHandler(_fixture.DbContext);

        var receiptId = await ReceiveAsync(10m);

        var beforeInspection = await handler.Handle(new GetMatchingWorklistQuery(), CancellationToken.None);
        Assert.True(beforeInspection.IsSuccess);
        Assert.Empty(beforeInspection.Value);

        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        var afterInspection = await handler.Handle(new GetMatchingWorklistQuery(), CancellationToken.None);
        Assert.True(afterInspection.IsSuccess);
        var item = Assert.Single(afterInspection.Value);
        Assert.Equal(_purchaseOrderId, item.PurchaseOrderId);
        Assert.Equal(10m, item.AcceptedQuantity);
        Assert.False(item.HasVariance);
    }

    [Fact]
    public async Task Worklist_VarianceOnly_FiltersToFlaggedOrders()
    {
        var receiptId = await ReceiveAsync(10m);
        await InspectAsync(receiptId, accepted: 10m, rejected: 0m);

        var handler = new GetMatchingWorklistQueryHandler(_fixture.DbContext);

        var beforeInvoice = await handler.Handle(new GetMatchingWorklistQuery(VarianceOnly: true), CancellationToken.None);
        Assert.Empty(beforeInvoice.Value);

        await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(_purchaseOrderId, "INV-1", new DateOnly(2026, 8, 1), 15m, 150m),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterInvoice = await handler.Handle(new GetMatchingWorklistQuery(VarianceOnly: true), CancellationToken.None);
        var item = Assert.Single(afterInvoice.Value);
        Assert.True(item.HasVariance);
    }

    [Fact]
    public async Task CaptureInvoice_ForAReceiptOnAnotherOrder_IsRejected()
    {
        var otherPo = PurchaseOrder.Create("PO-2", _fixture.DbContext.Suppliers.First().Id, _fixture.DbContext.Warehouses.First().Id);
        otherPo.AddLine(_itemId, 5m, unitCost: 10m);
        otherPo.Submit();
        otherPo.Approve();
        _fixture.DbContext.PurchaseOrders.Add(otherPo);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var receiptId = await ReceiveAsync(10m);

        var result = await CaptureHandler().Handle(
            new CaptureInvoiceReferenceCommand(
                otherPo.Id, "INV-X", new DateOnly(2026, 8, 1), 5m, 50m, GoodsReceiptId: receiptId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InvoiceReference.ReceiptNotOnOrder", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
