using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

public class GetWarehouseShortagesQueryHandlerTests : IDisposable
{
    // Postgres, not SQLite: the supplier-history fold takes MAX(CreatedAt), a DateTimeOffset aggregate the
    // SQLite provider refuses to translate (HIS-036, the same move HIS-025 made for the RFID list).
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public GetWarehouseShortagesQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
    }

    private GetWarehouseShortagesQueryHandler CreateHandler() => new(_fixture.DbContext);

    private async Task PostReceiptAsync(Guid itemId, decimal quantity)
    {
        // Through PostLedgerTransactionAsync, which wraps the post in a transaction the way
        // TransactionBehavior does in production (HIS-181). Called directly, the handler took the
        // inventory advisory lock outside a transaction and it protected nothing.
        var result = await _fixture.PostLedgerTransactionAsync(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, itemId, _warehouseId, quantity, null, null, null));

        Assert.True(result.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task Handle_ItemBelowMinQuantity_ReportsShortage()
    {
        var item = Item.Create("LOW1", "Low Stock Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        await PostReceiptAsync(item.Id, 3m);

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Lines);

        var line = result.Value.Lines[0];
        Assert.Equal(item.Id, line.ItemId);
        Assert.Equal(3m, line.QuantityOnHand);
        Assert.Equal(10m, line.MinQuantity);
        Assert.Equal(7m, line.ShortageQuantity);
    }

    [RequiresPostgresFact]
    public async Task Handle_ItemAboveMinQuantity_IsExcluded()
    {
        var item = Item.Create("OK1", "Well Stocked Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        await PostReceiptAsync(item.Id, 50m);

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [RequiresPostgresFact]
    public async Task Handle_ItemWithoutMinQuantity_IsNeverReported()
    {
        var item = Item.Create("NOTHRESHOLD1", "No Threshold Item", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [RequiresPostgresTheory]
    [InlineData(0, ShortageSeverity.Critical)]
    [InlineData(2, ShortageSeverity.High)]
    [InlineData(4, ShortageSeverity.Medium)]
    [InlineData(9, ShortageSeverity.Low)]
    public async Task Handle_ClassifiesSeverityByOnHandToMinRatio(decimal onHand, ShortageSeverity expectedSeverity)
    {
        var item = Item.Create("SEV1", "Severity Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        if (onHand > 0)
            await PostReceiptAsync(item.Id, onHand);

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedSeverity, result.Value.Lines[0].Severity);
    }

    [RequiresPostgresFact]
    public async Task Handle_SuggestsSupplierFromPurchaseHistory_MostRecentIsPrimary()
    {
        var item = Item.Create("SUG1", "Suggested Supplier Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        await PostReceiptAsync(item.Id, 1m);

        var order = PurchaseOrder.Create("PO-1", _supplierId, _warehouseId);
        order.AddLine(item.Id, 20m);
        _fixture.DbContext.PurchaseOrders.Add(order);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var suggestions = result.Value.Lines[0].SuggestedSuppliers;
        Assert.Single(suggestions);
        Assert.Equal(_supplierId, suggestions[0].SupplierId);
        Assert.True(suggestions[0].IsPrimary);
        Assert.Equal(20m, suggestions[0].TotalQuantityOrdered);
    }

    [RequiresPostgresFact]
    public async Task Handle_FilterByWarehouseId_OnlyReportsThatWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);

        var item = Item.Create("MULTI1", "Multi Warehouse Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        await PostReceiptAsync(item.Id, 2m);

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(_warehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Lines);
        Assert.Equal(_warehouseId, result.Value.Lines[0].WarehouseId);
    }

    [RequiresPostgresFact]
    public async Task Handle_ItemWithThresholdAndNoTransactionsEver_ReportsAsCriticalInEveryActiveWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);

        var item = Item.Create("NEW1", "Never Stocked Item", _categoryId, _uomId, minQuantity: 5m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);
        Assert.All(result.Value.Lines, line =>
        {
            Assert.Equal(0m, line.QuantityOnHand);
            Assert.Equal(ShortageSeverity.Critical, line.Severity);
        });
    }

    [RequiresPostgresFact]
    public async Task Handle_ItemWithThresholdAndNoTransactionsEver_IgnoresInactiveWarehouses()
    {
        var inactiveWarehouse = Warehouse.Create("WH2", "Inactive Warehouse");
        inactiveWarehouse.Deactivate();
        _fixture.DbContext.Warehouses.Add(inactiveWarehouse);

        var item = Item.Create("NEW2", "Never Stocked Item Two", _categoryId, _uomId, minQuantity: 5m);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Lines);
        Assert.Equal(_warehouseId, result.Value.Lines[0].WarehouseId);
    }

    [RequiresPostgresFact]
    public async Task Handle_SummaryCountsMatchLineSeverities()
    {
        var criticalItem = Item.Create("CRIT1", "Critical Item", _categoryId, _uomId, minQuantity: 10m);
        var highItem = Item.Create("HIGH1", "High Item", _categoryId, _uomId, minQuantity: 10m);
        _fixture.DbContext.Items.AddRange(criticalItem, highItem);
        _fixture.DbContext.SaveChanges();

        await PostReceiptAsync(highItem.Id, 2m);

        var result = await CreateHandler().Handle(new GetWarehouseShortagesQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Summary.TotalRows);
        Assert.Equal(1, result.Value.Summary.CriticalCount);
        Assert.Equal(1, result.Value.Summary.HighCount);
    }

    public void Dispose() => _fixture.Dispose();
}
