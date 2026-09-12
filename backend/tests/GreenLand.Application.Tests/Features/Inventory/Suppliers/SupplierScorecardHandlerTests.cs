using GreenLand.Application.Features.Inventory.Suppliers.Queries.GetSupplierScorecard;
using GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSupplierScorecards;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Suppliers;

public class SupplierScorecardHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;

    public SupplierScorecardHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
    }

    private GetSupplierScorecardQueryHandler CreateGetHandler() => new(_fixture.DbContext);

    private ListSupplierScorecardsQueryHandler CreateListHandler() => new(_fixture.DbContext);

    private Guid CreateSupplier(string code)
    {
        var supplier = Supplier.Create(code, $"{code} Name");
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();
        return supplier.Id;
    }

    private Guid CreateItem(string code)
    {
        var item = Item.Create(code, $"{code} Name", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        return item.Id;
    }

    /// <summary>
    /// Creates a PO with one line for the given item/quantity, submits+approves it, then records a
    /// GoodsReceipt against it at receivedAt with the given unit cost and received quantity (defaults
    /// to fully received). Mirrors GetStockValuationQueryHandlerTests' RecordReceiptCostAsync pattern.
    /// </summary>
    private (Guid PoId, Guid ReceiptId) CreatePoWithReceipt(
        Guid supplierId, Guid itemId, decimal orderedQuantity, DateTimeOffset createdAt, DateTimeOffset receivedAt,
        decimal? receivedQuantity = null, decimal? unitCost = null)
    {
        // Unique, and inside the column's 32 characters. "PO-" plus a full N-format Guid is 35, which
        // SQLite stored happily -- it does not enforce varchar lengths -- and Postgres rejects with
        // 22001. Real numbers come from DocumentNumberGenerator and are nothing like this long.
        var po = PurchaseOrder.Create($"PO-{Guid.NewGuid():N}"[..24], supplierId, _warehouseId);
        po.AddLine(itemId, orderedQuantity);
        po.Submit();
        po.Approve();
        _fixture.DbContext.PurchaseOrders.Add(po);
        _fixture.DbContext.SaveChanges();

        // The AuditableEntitySaveChangesInterceptor stamps CreatedAt=now on the Added-state save above,
        // overwriting anything set beforehand -- so backdate it via a second, Modified-state save instead,
        // which the interceptor only stamps UpdatedAt for, leaving our CreatedAt value intact.
        po.CreatedAt = createdAt;
        _fixture.DbContext.PurchaseOrders.Update(po);
        _fixture.DbContext.SaveChanges();

        var poLineId = po.Lines.First().Id;
        var actualReceived = receivedQuantity ?? orderedQuantity;

        po.RecordReceipt(poLineId, actualReceived);
        _fixture.DbContext.SaveChanges();

        var receipt = GoodsReceipt.Create(id => $"GRN-{id.ToString()[^8..]}", po.Id, po.WarehouseId, receivedAt);
        receipt.AddLine(poLineId, itemId, actualReceived, unitCost: unitCost);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (po.Id, receipt.Id);
    }

    [RequiresPostgresFact]
    public async Task Handle_SupplierWithNoActivity_ShowsInsufficientDataEverywhere()
    {
        var supplierId = CreateSupplier("NOACT");

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var scorecard = result.Value;

        Assert.False(scorecard.HasAnyCompletedActivity);
        Assert.False(scorecard.DeliveryTimeliness.HasSufficientData);
        Assert.Null(scorecard.DeliveryTimeliness.Score);
        Assert.False(scorecard.FulfillmentCompleteness.HasSufficientData);
        Assert.Null(scorecard.FulfillmentCompleteness.FulfillmentPercent);
        Assert.False(scorecard.PriceConsistency.HasSufficientData);
        Assert.Null(scorecard.PriceConsistency.Score);
        Assert.Null(scorecard.OverallScore);
    }

    [RequiresPostgresFact]
    public async Task Handle_UnknownSupplier_ReturnsNotFound()
    {
        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.False(result.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task Handle_DeliveryTimeliness_ComputesAverageDaysAndScore()
    {
        var supplierId = CreateSupplier("FAST1");
        var itemId = CreateItem("ITM1");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-100);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(5));
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate.AddDays(20), baseDate.AddDays(25));

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var delivery = result.Value.DeliveryTimeliness;

        Assert.True(delivery.HasSufficientData);
        Assert.Equal(2, delivery.CompletedDeliveryCount);
        Assert.Equal(5d, delivery.AverageDaysToDeliver);
        Assert.NotNull(delivery.Score);
        // 5 days out of a 30-day threshold => (1 - 5/30) * 100 ~= 83
        Assert.Equal(83, delivery.Score);
    }

    [RequiresPostgresFact]
    public async Task Handle_DeliveryTimeliness_IgnoresAVoidedReceipt()
    {
        var supplierId = CreateSupplier("VOID1");
        var itemId = CreateItem("ITM1");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-100);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(5));
        // A second delivery, very late -- then voided. It must not drag the average down: the hospital
        // has disowned the document, so the supplier gets neither credit nor blame for it.
        var (_, voidedReceiptId) = CreatePoWithReceipt(supplierId, itemId, 10m, baseDate.AddDays(20), baseDate.AddDays(60));
        var voided = _fixture.DbContext.GoodsReceipts.Single(r => r.Id == voidedReceiptId);
        voided.Void();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var delivery = result.Value.DeliveryTimeliness;

        Assert.Equal(1, delivery.CompletedDeliveryCount);
        Assert.Equal(5d, delivery.AverageDaysToDeliver);
    }

    [RequiresPostgresFact]
    public async Task Handle_FulfillmentCompleteness_ComputesPercentAcrossLines()
    {
        var supplierId = CreateSupplier("PART1");
        var itemId = CreateItem("ITM2");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-50);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(2), receivedQuantity: 10m);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(2), receivedQuantity: 5m);

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var fulfillment = result.Value.FulfillmentCompleteness;

        Assert.True(fulfillment.HasSufficientData);
        Assert.Equal(20m, fulfillment.TotalOrderedQuantity);
        Assert.Equal(15m, fulfillment.TotalReceivedQuantity);
        Assert.Equal(75m, fulfillment.FulfillmentPercent);
    }

    [RequiresPostgresFact]
    public async Task Handle_PriceConsistency_SingleDataPointPerItem_FlaggedInsufficient()
    {
        var supplierId = CreateSupplier("ONEPRICE");
        var itemId = CreateItem("ITM3");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-30);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(2), unitCost: 5m);

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var price = result.Value.PriceConsistency;

        Assert.False(price.HasSufficientData);
        Assert.Null(price.Score);
        Assert.Equal(0, price.ItemsWithMultiplePricePoints);

        // Other criteria (delivery, fulfillment) still compute fine despite insufficient price data.
        Assert.True(result.Value.DeliveryTimeliness.HasSufficientData);
        Assert.True(result.Value.FulfillmentCompleteness.HasSufficientData);
        Assert.NotNull(result.Value.OverallScore);
    }

    [RequiresPostgresFact]
    public async Task Handle_PriceConsistency_ConsistentPricing_ScoresHigh()
    {
        var supplierId = CreateSupplier("STABLE1");
        var itemId = CreateItem("ITM4");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-30);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(2), unitCost: 5m);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate.AddDays(10), baseDate.AddDays(12), unitCost: 5m);

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var price = result.Value.PriceConsistency;

        Assert.True(price.HasSufficientData);
        Assert.Equal(1, price.ItemsWithMultiplePricePoints);
        Assert.Equal(100m, price.Score);
    }

    [RequiresPostgresFact]
    public async Task Handle_PriceConsistency_VariablePricing_ScoresLowerThanStable()
    {
        var supplierId = CreateSupplier("VARY1");
        var itemId = CreateItem("ITM5");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-30);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate, baseDate.AddDays(2), unitCost: 4m);
        CreatePoWithReceipt(supplierId, itemId, 10m, baseDate.AddDays(10), baseDate.AddDays(12), unitCost: 8m);

        var result = await CreateGetHandler().Handle(new GetSupplierScorecardQuery(supplierId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var price = result.Value.PriceConsistency;

        Assert.True(price.HasSufficientData);
        // spread = (8-4)/6 * 100 = 66.67 => score = 100 - 66.67 = 33.33
        Assert.True(price.Score < 100m);
        Assert.True(price.Score > 0m);
    }

    [RequiresPostgresFact]
    public async Task Handle_ListSupplierScorecards_SortsByOverallScoreDescendingNullsLast()
    {
        var goodSupplierId = CreateSupplier("GOOD1");
        var poorSupplierId = CreateSupplier("POOR1");
        var noActivitySupplierId = CreateSupplier("NONE1");

        var itemGood = CreateItem("GITM");
        var itemPoor = CreateItem("PITM");

        var baseDate = DateTimeOffset.UtcNow.AddDays(-30);

        // Good supplier: fast delivery, full fulfillment, stable price.
        CreatePoWithReceipt(goodSupplierId, itemGood, 10m, baseDate, baseDate.AddDays(1), receivedQuantity: 10m, unitCost: 5m);
        CreatePoWithReceipt(goodSupplierId, itemGood, 10m, baseDate.AddDays(5), baseDate.AddDays(6), receivedQuantity: 10m, unitCost: 5m);

        // Poor supplier: slow delivery, partial fulfillment, volatile price.
        CreatePoWithReceipt(poorSupplierId, itemPoor, 10m, baseDate, baseDate.AddDays(29), receivedQuantity: 3m, unitCost: 2m);
        CreatePoWithReceipt(poorSupplierId, itemPoor, 10m, baseDate.AddDays(5), baseDate.AddDays(34), receivedQuantity: 3m, unitCost: 20m);

        var result = await CreateListHandler().Handle(new ListSupplierScorecardsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Count);

        var indexOfGood = result.Value.ToList().FindIndex(s => s.SupplierId == goodSupplierId);
        var indexOfPoor = result.Value.ToList().FindIndex(s => s.SupplierId == poorSupplierId);
        var indexOfNone = result.Value.ToList().FindIndex(s => s.SupplierId == noActivitySupplierId);

        Assert.True(indexOfGood < indexOfPoor, "Better-scoring supplier should rank above the poorer one.");
        Assert.True(indexOfPoor < indexOfNone, "Suppliers with a computable score should rank above one with none.");
        Assert.Null(result.Value.First(s => s.SupplierId == noActivitySupplierId).OverallScore);
    }

    [RequiresPostgresFact]
    public async Task Handle_ListSupplierScorecards_ExcludesInactiveByDefault()
    {
        var activeSupplierId = CreateSupplier("ACTIVE1");
        var inactiveSupplier = Supplier.Create("INACTIVE1", "Inactive Supplier");
        inactiveSupplier.Deactivate();
        _fixture.DbContext.Suppliers.Add(inactiveSupplier);
        _fixture.DbContext.SaveChanges();

        var result = await CreateListHandler().Handle(new ListSupplierScorecardsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value, s => s.SupplierId == activeSupplierId);
        Assert.DoesNotContain(result.Value, s => s.SupplierId == inactiveSupplier.Id);

        var withInactiveResult = await CreateListHandler().Handle(new ListSupplierScorecardsQuery(IncludeInactive: true), CancellationToken.None);
        Assert.True(withInactiveResult.IsSuccess);
        Assert.Contains(withInactiveResult.Value, s => s.SupplierId == inactiveSupplier.Id);
    }

    [RequiresPostgresFact]
    public async Task Handle_ListSupplierScorecards_NoSuppliers_ReturnsEmpty()
    {
        var result = await CreateListHandler().Handle(new ListSupplierScorecardsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
