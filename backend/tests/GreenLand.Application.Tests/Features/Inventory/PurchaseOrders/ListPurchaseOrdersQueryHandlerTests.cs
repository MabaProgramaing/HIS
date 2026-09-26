using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

public class ListPurchaseOrdersQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public ListPurchaseOrdersQueryHandlerTests()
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
    }

    private ListPurchaseOrdersQueryHandler CreateHandler() => new(_fixture.DbContext);

    private PurchaseOrder CreatePurchaseOrder(
        string number, Guid? supplierId = null, Guid? warehouseId = null, Action<PurchaseOrder>? configure = null)
    {
        var po = PurchaseOrder.Create(number, supplierId ?? _supplierId, warehouseId ?? _warehouseId);
        po.AddLine(_itemId, 5m);

        // The order reaches the table in the state the test wants. Inserting it and then attaching a
        // detached copy is the shape the child-insert guard refuses (HIS-104), and it was never needed.
        configure?.Invoke(po);

        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return po;
    }

    // Guid.CreateVersion7() is time-ordered at millisecond granularity only; the sub-millisecond
    // bits are random, so two entities created faster than 1ms apart are not guaranteed to sort in
    // creation order. A tiny delay between creations keeps ordering/pagination tests deterministic
    // without weakening what they verify (real-world traffic is nowhere near this dense).
    private async Task<PurchaseOrder> CreatePurchaseOrderSpacedAsync(string number)
    {
        var po = CreatePurchaseOrder(number);
        await Task.Delay(2);
        return po;
    }

    [Fact]
    public async Task Handle_NoOrders_ReturnsEmptyPage()
    {
        var result = await CreateHandler().Handle(new ListPurchaseOrdersQuery(null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Handle_ReturnsOrderWithJoinedSupplierAndWarehouseNames()
    {
        CreatePurchaseOrder("PO-1");

        var result = await CreateHandler().Handle(new ListPurchaseOrdersQuery(null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("Supplier One", result.Value.Items[0].SupplierName);
        Assert.Equal("Warehouse One", result.Value.Items[0].WarehouseName);
    }

    [Fact]
    public async Task Handle_ProjectsSupplierAndWarehouseArabicNames()
    {
        var supplier = Supplier.Create("SUP-AR", "Arabic Supplier", arabicName: "المورد");
        var warehouse = Warehouse.Create("WH-AR", "Arabic Warehouse", arabicName: "المخزن");
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();
        CreatePurchaseOrder("PO-AR", supplier.Id, warehouse.Id);

        var result = await CreateHandler().Handle(new ListPurchaseOrdersQuery(null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value.Items);
        Assert.Equal("المورد", dto.SupplierArabicName);
        Assert.Equal("المخزن", dto.WarehouseArabicName);
    }

    [Fact]
    public async Task Handle_FilterByStatus_OnlyReturnsMatchingStatus()
    {
        CreatePurchaseOrder("PO-DRAFT");
        CreatePurchaseOrder("PO-SUBMITTED", configure: po => po.Submit());

        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(PurchaseOrderStatus.Submitted, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("PO-SUBMITTED", result.Value.Items[0].Number);
    }

    [Fact]
    public async Task Handle_FilterBySupplierId_ExcludesOtherSuppliers()
    {
        var otherSupplier = Supplier.Create("SUP2", "Supplier Two");
        _fixture.DbContext.Suppliers.Add(otherSupplier);
        _fixture.DbContext.SaveChanges();

        CreatePurchaseOrder("PO-1");
        CreatePurchaseOrder("PO-2", supplierId: otherSupplier.Id);

        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, _supplierId, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("PO-1", result.Value.Items[0].Number);
    }

    [Fact]
    public async Task Handle_FilterByWarehouseId_ExcludesOtherWarehouses()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        CreatePurchaseOrder("PO-1");
        CreatePurchaseOrder("PO-2", warehouseId: otherWarehouse.Id);

        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, _warehouseId, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("PO-1", result.Value.Items[0].Number);
    }

    [Fact]
    public async Task Handle_SearchMatchesPurchaseOrderNumber()
    {
        CreatePurchaseOrder("PO-UNIQUE-42");
        CreatePurchaseOrder("PO-OTHER");

        var result = await CreateHandler().Handle(new ListPurchaseOrdersQuery(null, null, null, "UNIQUE", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("PO-UNIQUE-42", result.Value.Items[0].Number);
    }

    [Fact]
    public async Task Handle_OrdersNewestFirst()
    {
        await CreatePurchaseOrderSpacedAsync("PO-1");
        await CreatePurchaseOrderSpacedAsync("PO-2");
        CreatePurchaseOrder("PO-3");

        var result = await CreateHandler().Handle(new ListPurchaseOrdersQuery(null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["PO-3", "PO-2", "PO-1"], result.Value.Items.Select(i => i.Number));
    }

    [Fact]
    public async Task Handle_PageSizeLimitsResultsAndSetsNextCursor()
    {
        await CreatePurchaseOrderSpacedAsync("PO-1");
        await CreatePurchaseOrderSpacedAsync("PO-2");
        CreatePurchaseOrder("PO-3");

        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, null, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.NotNull(result.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_AfterIdContinuesFromCursor()
    {
        await CreatePurchaseOrderSpacedAsync("PO-1");
        await CreatePurchaseOrderSpacedAsync("PO-2");
        CreatePurchaseOrder("PO-3");

        var firstPage = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, null, PageSize: 2), CancellationToken.None);
        var secondPage = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, firstPage.Value.NextCursor, PageSize: 2), CancellationToken.None);

        Assert.True(secondPage.IsSuccess);
        Assert.Single(secondPage.Value.Items);
        Assert.Equal("PO-1", secondPage.Value.Items[0].Number);
        Assert.Null(secondPage.Value.NextCursor);
    }

    [Fact]
    public async Task Handle_ReportsTotalCountAcrossEveryPage()
    {
        // The defect this exists to prevent: the frontend counted the rows it was handed and
        // labelled the result "Total orders". Under cursor paging that is the page size, so a
        // purchasing screen with three orders and a page size of two reported two.
        await CreatePurchaseOrderSpacedAsync("PO-1");
        await CreatePurchaseOrderSpacedAsync("PO-2");
        CreatePurchaseOrder("PO-3");

        var firstPage = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, null, PageSize: 2), CancellationToken.None);
        var secondPage = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, firstPage.Value.NextCursor, PageSize: 2), CancellationToken.None);

        Assert.Equal(2, firstPage.Value.Items.Count);
        Assert.Equal(3, firstPage.Value.TotalCount);

        // The cursor means "rows after this one". Counting with it applied would shrink the total on
        // every page, so the number would change as the person pressed Load more.
        Assert.Single(secondPage.Value.Items);
        Assert.Equal(3, secondPage.Value.TotalCount);
    }

    [Fact]
    public async Task Handle_TotalCountReflectsFilters()
    {
        // A total that ignored the filters would be worse than none: the list would show two rows
        // under "Total orders: 3" and look like it was hiding something.
        var otherSupplier = Supplier.Create("SUP2", "Supplier Two");
        _fixture.DbContext.Suppliers.Add(otherSupplier);
        _fixture.DbContext.SaveChanges();

        await CreatePurchaseOrderSpacedAsync("PO-1");
        await CreatePurchaseOrderSpacedAsync("PO-2");
        CreatePurchaseOrder("PO-3", supplierId: otherSupplier.Id);

        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, _supplierId, null, null, null), CancellationToken.None);

        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(2, result.Value.TotalCount);
    }

    [Fact]
    public async Task Handle_NoOrders_ReportsZeroRatherThanUnknown()
    {
        // Zero and "not counted" are different answers, and the client renders them differently.
        var result = await CreateHandler().Handle(
            new ListPurchaseOrdersQuery(null, null, null, null, null), CancellationToken.None);

        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
    }

    public void Dispose() => _fixture.Dispose();
}
