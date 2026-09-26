using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.GoodsReceipts;

public class ListGoodsReceiptsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public ListGoodsReceiptsQueryHandlerTests()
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

        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;

        _itemId = item.Id;
    }

    private readonly Guid _itemId;

    private async Task<Guid> CreateReceivedPurchaseOrderAsync(string poNumber, string? referenceNumber, decimal quantity)
    {
        var po = PurchaseOrder.Create(poNumber, _supplierId, _warehouseId);
        po.AddLine(_itemId, quantity);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        var lineId = po.Lines.First().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CreateGoodsReceiptCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(po.Id, referenceNumber, [new CreateGoodsReceiptLineInput(lineId, quantity)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Guid.CreateVersion7() is time-ordered at millisecond granularity only; callers that
        // create several receipts back-to-back in ordering/pagination tests need this gap so their
        // relative order is deterministic (real-world traffic is nowhere near this dense).
        await Task.Delay(2);

        return po.Id;
    }

    private ListGoodsReceiptsQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_NoReceipts_ReturnsEmptyPage()
    {
        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Null(result.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_ReturnsReceiptWithJoinedSupplierAndWarehouseNames()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", "DN-100", 5m);

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);

        var receipt = result.Value.Items[0];
        Assert.Equal("PO-1", receipt.PurchaseOrderNumber);
        Assert.Equal("Supplier One", receipt.SupplierName);
        Assert.Equal("Warehouse One", receipt.WarehouseName);
        Assert.Equal("DN-100", receipt.ReferenceNumber);
    }

    [Fact]
    public async Task Handle_SearchMatchesReceiptNumber()
    {
        var poId = await CreateReceivedPurchaseOrderAsync("PO-1", null, 5m);

        var receiptNumber = _fixture.DbContext.GoodsReceipts.Single(g => g.PurchaseOrderId == poId).Number;

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery(receiptNumber, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
    }

    [Fact]
    public async Task Handle_SearchMatchesReferenceNumber()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", "DN-UNIQUE-42", 5m);
        await CreateReceivedPurchaseOrderAsync("PO-2", "DN-OTHER", 5m);

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery("UNIQUE", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("DN-UNIQUE-42", result.Value.Items[0].ReferenceNumber);
    }

    [Fact]
    public async Task Handle_SearchWithNoMatches_ReturnsEmpty()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", "DN-100", 5m);

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery("nonexistent", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Handle_OrdersNewestFirst()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-2", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-3", null, 5m);

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["PO-3", "PO-2", "PO-1"], result.Value.Items.Select(i => i.PurchaseOrderNumber));
    }

    [Fact]
    public async Task Handle_PageSizeLimitsResultsAndSetsNextCursor()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-2", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-3", null, 5m);

        var result = await CreateHandler().Handle(new ListGoodsReceiptsQuery(null, null, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.NotNull(result.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_AfterIdContinuesFromCursor()
    {
        await CreateReceivedPurchaseOrderAsync("PO-1", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-2", null, 5m);
        await CreateReceivedPurchaseOrderAsync("PO-3", null, 5m);

        var firstPage = await CreateHandler().Handle(new ListGoodsReceiptsQuery(null, null, PageSize: 2), CancellationToken.None);
        var secondPage = await CreateHandler().Handle(
            new ListGoodsReceiptsQuery(null, firstPage.Value.NextCursor, PageSize: 2), CancellationToken.None);

        Assert.True(secondPage.IsSuccess);
        Assert.Single(secondPage.Value.Items);
        Assert.Equal("PO-1", secondPage.Value.Items[0].PurchaseOrderNumber);
        Assert.Null(secondPage.Value.NextCursor);
    }

    public void Dispose() => _fixture.Dispose();
}
