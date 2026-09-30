using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Asns;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Asns;

/// <summary>
/// Advance shipping notices: announced against an order, received into a goods receipt.
///
/// The property that matters is that a notice is a <i>forecast</i>, not a movement. Announcing it
/// touches no balance and commits nothing on the order; cancelling it therefore has nothing to
/// release; and receiving it creates exactly the receipt the dock would have keyed by hand, into
/// PendingInspection, with the announced quantities.
/// </summary>
public class AsnFeatureTests : IDisposable
{
    private const string ValidSscc = "340123451111111111";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _purchaseOrderLineId;

    public AsnFeatureTests()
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

        var po = PurchaseOrder.Create("PO-ASN-1", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 100m, unitCost: 2m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        _purchaseOrderId = po.Id;
        _purchaseOrderLineId = po.Lines.First().Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> CreateAsync(params CreateAsnLineInput[] lines)
    {
        var result = await new CreateAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(new CreateAsnCommand(_purchaseOrderId, new DateOnly(2026, 10, 1), "TRK-1", "DISPATCH-7", Lines: lines), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<Result> AnnounceAsync(Guid asnId)
    {
        var result = await new AnnounceAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new AnnounceAsnCommand(asnId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        return result;
    }

    private CreateGoodsReceiptFromAsnCommandHandler ReceiveHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, _clock,
            new CreateGoodsReceiptCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
                _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() }));

    /// <summary>
    /// A second line on a notice that already exists actually reaches the table (HIS-104).
    ///
    /// It did not before: the notice is loaded and tracked, the line carries an Id assigned in the
    /// entity, and EF reads a set key as "this row exists" -- so the INSERT went out as an UPDATE of
    /// a row nobody had written. Nothing in the suite covered adding a line to an existing notice,
    /// which is how it survived.
    /// </summary>
    [Fact]
    public async Task AddLine_ToANoticeThatAlreadyExists_InsertsTheLine()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 40m, ValidSscc, "LOT-A", new DateOnly(2027, 1, 31)));

        var result = await new AddAsnLineCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AddAsnLineCommand(asnId, _purchaseOrderLineId, 25m, LotNumber: "LOT-B"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await _fixture.DbContext.AdvanceShippingNoticeLines.AsNoTracking()
            .Where(l => l.AdvanceShippingNoticeId == asnId)
            .ToListAsync();

        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.Id == result.Value && l.LotNumber == "LOT-B" && l.AnnouncedQuantity == 25m);
    }

    [Fact]
    public async Task Create_DrawsANumberAndKeepsTheLines()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 40m, ValidSscc, "LOT-A", new DateOnly(2027, 1, 31)));

        var asn = await _fixture.DbContext.AdvanceShippingNotices.AsNoTracking().Include(a => a.Lines).SingleAsync(a => a.Id == asnId);

        Assert.False(string.IsNullOrWhiteSpace(asn.Number));
        Assert.Equal(AdvanceShippingNoticeStatus.Draft, asn.Status);
        Assert.Equal(_warehouseId, asn.WarehouseId);

        var line = Assert.Single(asn.Lines);
        Assert.Equal(_itemId, line.ItemId);
        Assert.Equal(ValidSscc, line.Sscc);
    }

    /// <summary>A line that is not on the order is refused at creation, not discovered on the dock.</summary>
    [Fact]
    public async Task Create_WithALineNotOnTheOrder_IsRefused()
    {
        var result = await new CreateAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(
                new CreateAsnCommand(_purchaseOrderId, new DateOnly(2026, 10, 1), Lines: [new CreateAsnLineInput(Guid.NewGuid(), 10m)]),
                CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.InvalidLine", result.FirstError.Code);
    }

    /// <summary>An SSCC that fails its check digit will never scan, so it is refused here.</summary>
    [Fact]
    public async Task Create_WithABadSscc_IsRefused()
    {
        var result = await new CreateAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(
                new CreateAsnCommand(_purchaseOrderId, new DateOnly(2026, 10, 1),
                    Lines: [new CreateAsnLineInput(_purchaseOrderLineId, 10m, Sscc: "340123451111111110")]),
                CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.InvalidLine", result.FirstError.Code);
    }

    [Fact]
    public async Task Announce_WithinOutstanding_Succeeds()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 60m));

        var result = await AnnounceAsync(asnId);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var asn = await _fixture.DbContext.AdvanceShippingNotices.AsNoTracking().SingleAsync(a => a.Id == asnId);
        Assert.Equal(AdvanceShippingNoticeStatus.Announced, asn.Status);
        Assert.NotNull(asn.AnnouncedAt);
    }

    /// <summary>
    /// What is outstanding is what is still receivable less what other open notices already claim:
    /// two trucks cannot both be carrying the last of the order.
    /// </summary>
    [Fact]
    public async Task Announce_BeyondOutstanding_IsRefusedNamingTheItem()
    {
        var first = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 70m));
        Assert.True((await AnnounceAsync(first)).IsSuccess);

        var second = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 40m));
        var result = await AnnounceAsync(second);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.ExceedsOutstanding", result.FirstError.Code);
        Assert.Contains("ITEM1", result.FirstError.Message);
        Assert.Contains("30", result.FirstError.Message);
    }

    [Fact]
    public async Task Announce_WithNoLines_IsRefused()
    {
        var asnId = await CreateAsync();

        var result = await AnnounceAsync(asnId);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.NoLines", result.FirstError.Code);
    }

    /// <summary>The whole point: a receipt from a notice is the receipt the dock would have keyed, into PendingInspection.</summary>
    [Fact]
    public async Task Receive_CreatesAPendingInspectionReceiptWithTheAnnouncedQuantitiesAndLinksBoth()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 60m, ValidSscc, "LOT-A", new DateOnly(2027, 1, 31)));
        Assert.True((await AnnounceAsync(asnId)).IsSuccess);

        var result = await ReceiveHandler().Handle(
            new CreateGoodsReceiptFromAsnCommand(asnId, DeliveryNoteNumber: "DN-9"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var receipt = await _fixture.DbContext.GoodsReceipts.AsNoTracking().Include(g => g.Lines).SingleAsync(g => g.Id == result.Value);
        Assert.Equal(GoodsReceiptStatus.PendingInspection, receipt.Status);
        Assert.Equal(asnId, receipt.AdvanceShippingNoticeId);
        Assert.Equal("DN-9", receipt.DeliveryNoteNumber);

        var line = Assert.Single(receipt.Lines);
        Assert.Equal(60m, line.Quantity);
        Assert.Equal("LOT-A", line.LotNumber);
        Assert.Equal(StockStatus.PendingInspection, line.ReceivedIntoStatus);

        var asn = await _fixture.DbContext.AdvanceShippingNotices.AsNoTracking().SingleAsync(a => a.Id == asnId);
        Assert.Equal(AdvanceShippingNoticeStatus.Received, asn.Status);
        Assert.Equal(receipt.Id, asn.GoodsReceiptId);

        // Stock entered the way it always does: under the received-not-available rule.
        var pending = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == _itemId && t.StockStatus == StockStatus.PendingInspection)
            .SumAsync(t => t.Quantity);
        Assert.Equal(60m, pending);

        var poLine = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == _purchaseOrderId).SelectMany(p => p.Lines).SingleAsync();
        Assert.Equal(60m, poLine.ReceivedQuantity);
    }

    [Fact]
    public async Task Receive_ADraftNotice_IsRefused()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 10m));

        var result = await ReceiveHandler().Handle(new CreateGoodsReceiptFromAsnCommand(asnId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.NotAnnounced", result.FirstError.Code);
    }

    /// <summary>A notice never committed anything on the order, so cancelling it releases nothing.</summary>
    [Fact]
    public async Task Cancel_AnAnnouncedNotice_ChangesNothingOnTheOrder()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 60m));
        Assert.True((await AnnounceAsync(asnId)).IsSuccess);

        var before = await _fixture.DbContext.PurchaseOrders.AsNoTracking().Include(p => p.Lines).SingleAsync(p => p.Id == _purchaseOrderId);

        var result = await new CancelAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelAsnCommand(asnId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var after = await _fixture.DbContext.PurchaseOrders.AsNoTracking().Include(p => p.Lines).SingleAsync(p => p.Id == _purchaseOrderId);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.TotalOpenQuantity, after.TotalOpenQuantity);
        Assert.Equal(before.Lines.Single().ReceivedQuantity, after.Lines.Single().ReceivedQuantity);
        Assert.Empty(await _fixture.DbContext.InventoryTransactions.AsNoTracking().ToListAsync());

        var asn = await _fixture.DbContext.AdvanceShippingNotices.AsNoTracking().SingleAsync(a => a.Id == asnId);
        Assert.Equal(AdvanceShippingNoticeStatus.Cancelled, asn.Status);

        // And the quantity it had claimed is outstanding again for the next notice.
        var next = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 100m));
        Assert.True((await AnnounceAsync(next)).IsSuccess);
    }

    [Fact]
    public async Task Cancel_AReceivedNotice_IsRefused()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 10m));
        Assert.True((await AnnounceAsync(asnId)).IsSuccess);
        Assert.True((await ReceiveHandler().Handle(new CreateGoodsReceiptFromAsnCommand(asnId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new CancelAsnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelAsnCommand(asnId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Asn.NotCancellable", result.FirstError.Code);
    }

    [Fact]
    public async Task List_And_Get_ReturnTheNotice()
    {
        var asnId = await CreateAsync(new CreateAsnLineInput(_purchaseOrderLineId, 25m, ValidSscc));

        var list = await new ListAsnsQueryHandler(_fixture.DbContext)
            .Handle(new ListAsnsQuery(PurchaseOrderId: _purchaseOrderId), CancellationToken.None);

        var summary = Assert.Single(list.Value);
        Assert.Equal("PO-ASN-1", summary.PurchaseOrderNumber);
        Assert.Equal(1, summary.LineCount);
        Assert.Equal(25m, summary.TotalAnnouncedQuantity);

        var detail = await new GetAsnQueryHandler(_fixture.DbContext).Handle(new GetAsnQuery(asnId), CancellationToken.None);

        Assert.Equal("Supplier One", detail.Value.SupplierName);
        Assert.Equal("ITEM1", Assert.Single(detail.Value.Lines).ItemCode);
    }

    public void Dispose() => _fixture.Dispose();
}
