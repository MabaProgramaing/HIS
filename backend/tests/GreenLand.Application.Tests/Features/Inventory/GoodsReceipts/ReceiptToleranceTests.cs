using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.GoodsReceipts;

/// <summary>
/// Over- and under-receipt tolerance.
///
/// Over-receipt was an absolute block: ordered plus bonus, and one unit past it threw. That is wrong
/// for the things hospitals buy by weight or in supplier pack multiples, where 1,002 against an
/// order of 1,000 is an ordinary Tuesday — and refusing it means either turning away stock already
/// invoiced, or raising a second purchase order to receive two units.
///
/// The important test is the last one: with no policy configured, the strict behaviour is unchanged.
/// A tolerance nobody asked for must not quietly start accepting over-deliveries.
/// </summary>
public class ReceiptToleranceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _purchaseOrderLineId;

    public ReceiptToleranceTests()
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

        var po = PurchaseOrder.Create("PO-TOL-1", supplier.Id, warehouse.Id);
        po.AddLine(item.Id, 1000m, unitCost: 1m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        _purchaseOrderId = po.Id;
        _purchaseOrderLineId = po.Lines.First().Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void Tolerance(decimal overPercent, decimal underPercent = 0m, Guid? supplierId = null)
    {
        _fixture.DbContext.ReceiptTolerancePolicies.Add(
            ReceiptTolerancePolicy.Create(overPercent, underPercent, supplierId: supplierId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<GreenLand.Application.Common.Models.Result<Guid>> ReceiveAsync(decimal quantity)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() });

        return await handler.Handle(
            new CreateGoodsReceiptCommand(
                _purchaseOrderId,
                ReferenceNumber: "GRN-REF-1",
                Lines: [new CreateGoodsReceiptLineInput(_purchaseOrderLineId, Quantity: quantity, UnitCost: 1m)],
                DeliveryNoteNumber: "DN-1"),
            CancellationToken.None);
    }

    [Fact]
    public async Task WithNoPolicy_OverReceiptIsStillRefused()
    {
        var result = await ReceiveAsync(1001m);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.OverReceipt", result.FirstError.Code);
    }

    [Fact]
    public async Task WithinTolerance_OverReceiptIsAccepted()
    {
        Tolerance(overPercent: 2m);

        var result = await ReceiveAsync(1015m);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task BeyondTolerance_OverReceiptIsStillRefused()
    {
        Tolerance(overPercent: 2m);

        // 2% of 1,000 allows 1,020. This is a keying error, not a pack-size rounding.
        var result = await ReceiveAsync(1100m);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.OverReceipt", result.FirstError.Code);
    }

    /// <summary>
    /// A supplier's own tolerance beats the group-wide one, so a supplier known for short-shipping is
    /// not judged by a rule written for everyone else.
    /// </summary>
    [Fact]
    public async Task ASupplierPolicy_BeatsTheGeneralOne()
    {
        Tolerance(overPercent: 0m);
        Tolerance(overPercent: 10m, supplierId: _supplierId);

        var result = await ReceiveAsync(1050m);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
