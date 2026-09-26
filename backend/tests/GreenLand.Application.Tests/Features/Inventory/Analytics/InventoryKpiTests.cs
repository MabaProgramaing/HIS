using GreenLand.Application.Features.Inventory.Analytics;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Analytics;

/// <summary>
/// Covers the discipline these KPIs depend on (spec §30): a ratio with no basis is null rather than
/// zero, because "nothing measured" and "measured zero" mean opposite things and only one of them is
/// an achievement.
/// </summary>
public class InventoryKpiTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    private readonly Guid _warehouseId;
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _supplierId;

    public InventoryKpiTests()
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

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>A window wide enough to contain transactions stamped at creation time.</summary>
    private static GetInventoryKpisQuery WholeYear() =>
        new(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-1), DateOnly.FromDateTime(DateTime.UtcNow));

    private async Task<Guid> ItemAsync(string code, decimal? minQuantity = null)
    {
        var item = Item.Create(code, $"Item {code}", _categoryId, _uomId, minQuantity: minQuantity);
        _fixture.DbContext.Items.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return item.Id;
    }

    /// <summary>Records a receipt at a known cost so the item has a valuation basis.</summary>
    private async Task PriceAsync(Guid itemId, decimal unitCost, decimal quantity)
    {
        var po = PurchaseOrder.Create($"PO-{Guid.CreateVersion7().ToString()[^6..]}", _supplierId, _warehouseId);
        po.AddLine(itemId, quantity);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = GoodsReceipt.Create(
            id => $"GRN-{id.ToString()[^6..]}", po.Id, _warehouseId, DateTimeOffset.UtcNow);
        receipt.AddLine(po.Lines.First().Id, itemId, quantity, unitCost: unitCost);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task PostAsync(
        Guid itemId, InventoryTransactionType type, decimal quantity,
        StockStatus status = StockStatus.Available, string? reasonCode = null)
    {
        var tx = InventoryTransaction.Create(
            type, itemId, _warehouseId, quantity, reasonCode: reasonCode, stockStatus: status);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(tx, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<InventoryKpiReportDto> RunAsync(GetInventoryKpisQuery? query = null)
    {
        var result = await new GetInventoryKpisQueryHandler(_fixture.DbContext)
            .Handle(query ?? WholeYear(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static InventoryKpiDto Kpi(InventoryKpiReportDto report, string key) =>
        report.Kpis.Single(k => k.Key == key);

    [RequiresPostgresFact]
    public async Task AnEmptyWarehouse_ReportsNullsRatherThanZeroes()
    {
        // Nothing has been measured, which is not the same as measuring zero.
        var report = await RunAsync();

        Assert.Null(Kpi(report, "inventoryTurnover").Value);
        Assert.Null(Kpi(report, "daysOfStock").Value);
        Assert.Null(Kpi(report, "expiryWriteOffRate").Value);
        Assert.Null(Kpi(report, "stockAvailability").Value);
    }

    [RequiresPostgresFact]
    public async Task EveryRatioCarriesItsNumeratorAndDenominator()
    {
        // A percentage without its basis misleads: 100% of two items is not 100% of two thousand.
        var item = await ItemAsync("ITEM-A", minQuantity: 10m);
        await PriceAsync(item, 5m, 100m);
        await PostAsync(item, InventoryTransactionType.Receipt, 100m);
        await PostAsync(item, InventoryTransactionType.Issue, 40m);

        var report = await RunAsync();
        var availability = Kpi(report, "stockAvailability");

        Assert.NotNull(availability.Numerator);
        Assert.NotNull(availability.Denominator);
        Assert.Equal(1m, availability.Denominator);
    }

    [RequiresPostgresFact]
    public async Task Availability_CountsItemsAtOrAboveTheirMinimum()
    {
        var stocked = await ItemAsync("ITEM-OK", minQuantity: 10m);
        var short_ = await ItemAsync("ITEM-SHORT", minQuantity: 50m);

        await PostAsync(stocked, InventoryTransactionType.Receipt, 100m);
        await PostAsync(short_, InventoryTransactionType.Receipt, 20m);

        var report = await RunAsync();
        var availability = Kpi(report, "stockAvailability");

        Assert.Equal(2m, availability.Denominator);
        Assert.Equal(1m, availability.Numerator);
        Assert.Equal(50m, availability.Value);
    }

    [RequiresPostgresFact]
    public async Task Turnover_IsAnnualisedSoAQuarterDoesNotLookLikeACollapse()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 10m, 1000m);
        await PostAsync(item, InventoryTransactionType.Receipt, 200m);
        await PostAsync(item, InventoryTransactionType.Issue, 100m);

        // 100 issued at 10 = 1,000 consumed; 100 left at 10 = 1,000 held. Raw ratio 1.0 over a
        // ~91-day window, annualised to roughly 4. The window ends today because a transaction is
        // stamped when it is created.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var quarter = new GetInventoryKpisQuery(today.AddDays(-90), today);
        var report = await RunAsync(quarter);
        var turnover = Kpi(report, "inventoryTurnover");

        Assert.NotNull(turnover.Value);
        Assert.True(turnover.Value > 3.5m && turnover.Value < 4.5m,
            $"expected roughly 4 turns annualised, got {turnover.Value}");
    }

    [RequiresPostgresFact]
    public async Task DaysOfStock_IsNullWhenNothingWasConsumed()
    {
        // The stock would last forever, which is not a number worth printing.
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 10m, 100m);
        await PostAsync(item, InventoryTransactionType.Receipt, 100m);

        var report = await RunAsync();

        Assert.Null(Kpi(report, "daysOfStock").Value);
    }

    [RequiresPostgresFact]
    public async Task DaysOfStock_ReflectsTheObservedConsumptionRate()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 1m, 1000m);
        await PostAsync(item, InventoryTransactionType.Receipt, 730m);
        await PostAsync(item, InventoryTransactionType.Issue, 365m);

        // 365 consumed over 365 days = 1/day; 365 left = 365 days of cover.
        var report = await RunAsync();
        var days = Kpi(report, "daysOfStock");

        Assert.NotNull(days.Value);
        Assert.True(days.Value > 360m && days.Value < 370m, $"expected about a year of cover, got {days.Value}");
    }

    [RequiresPostgresFact]
    public async Task ExpiryWriteOffRate_MeasuresWhatWasLostAgainstWhatLeftTheShelf()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 5m, 200m);
        await PostAsync(item, InventoryTransactionType.Receipt, 200m);
        await PostAsync(item, InventoryTransactionType.Issue, 90m);
        await PostAsync(item, InventoryTransactionType.DisposalOut, 10m, reasonCode: "DISPOSAL_EXPIRED");

        var report = await RunAsync();
        var rate = Kpi(report, "expiryWriteOffRate");

        Assert.Equal(10m, rate.Value);
        Assert.False(rate.HigherIsBetter);
    }

    [RequiresPostgresFact]
    public async Task DisposalRate_CountsEveryDisposalNotJustExpiry()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 5m, 200m);
        await PostAsync(item, InventoryTransactionType.Receipt, 200m);
        await PostAsync(item, InventoryTransactionType.Issue, 80m);
        await PostAsync(item, InventoryTransactionType.DisposalOut, 10m, reasonCode: "DISPOSAL_EXPIRED");
        await PostAsync(item, InventoryTransactionType.DisposalOut, 10m, reasonCode: "DISPOSAL_DAMAGED");

        var report = await RunAsync();

        Assert.Equal(10m, Kpi(report, "expiryWriteOffRate").Value);
        Assert.Equal(20m, Kpi(report, "disposalRate").Value);
    }

    [RequiresPostgresFact]
    public async Task UnusableShare_CountsStockThatIsPresentButCannotBeIssued()
    {
        var item = await ItemAsync("ITEM-A");
        await PostAsync(item, InventoryTransactionType.Receipt, 75m);
        await PostAsync(item, InventoryTransactionType.Receipt, 25m, StockStatus.Quarantine);

        var report = await RunAsync();

        Assert.Equal(25m, Kpi(report, "unusableStockShare").Value);
    }

    [RequiresPostgresFact]
    public async Task StockValue_UsesTheMostRecentRecordedReceiptCost()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 5m, 100m);
        await PriceAsync(item, 8m, 100m);
        await PostAsync(item, InventoryTransactionType.Receipt, 50m);

        var report = await RunAsync();

        // 50 on hand at the latest cost of 8.
        Assert.Equal(400m, Kpi(report, "stockValue").Value);
    }

    [RequiresPostgresFact]
    public async Task ItemsWithNoRecordedCost_ContributeNothingRatherThanAGuess()
    {
        var item = await ItemAsync("ITEM-NOCOST");
        await PostAsync(item, InventoryTransactionType.Receipt, 100m);

        var report = await RunAsync();

        Assert.Null(Kpi(report, "stockValue").Value);
    }

    [RequiresPostgresFact]
    public async Task WriteOffs_AreRankedByValueNotQuantity()
    {
        // Ten expensive units matter more than a hundred cheap ones.
        var expensive = await ItemAsync("ITEM-EXP");
        var cheap = await ItemAsync("ITEM-CHEAP");

        await PriceAsync(expensive, 500m, 100m);
        await PriceAsync(cheap, 1m, 500m);

        await PostAsync(expensive, InventoryTransactionType.Receipt, 100m);
        await PostAsync(cheap, InventoryTransactionType.Receipt, 500m);
        await PostAsync(expensive, InventoryTransactionType.DisposalOut, 10m, reasonCode: "DISPOSAL_EXPIRED");
        await PostAsync(cheap, InventoryTransactionType.DisposalOut, 100m, reasonCode: "DISPOSAL_EXPIRED");

        var report = await RunAsync();

        Assert.Equal(expensive, report.TopExpiryWriteOffs[0].ItemId);
        Assert.Equal(5000m, report.TopExpiryWriteOffs[0].EstimatedValue);
    }

    [RequiresPostgresFact]
    public async Task SlowMoving_ListsNeverIssuedItemsFirst()
    {
        var moving = await ItemAsync("ITEM-MOVING");
        var stagnant = await ItemAsync("ITEM-STAGNANT");

        await PostAsync(moving, InventoryTransactionType.Receipt, 100m);
        await PostAsync(moving, InventoryTransactionType.Issue, 50m);
        await PostAsync(stagnant, InventoryTransactionType.Receipt, 100m);

        var report = await RunAsync();

        // Never issued at all is the worst case, and null days-of-stock says so honestly.
        Assert.Equal(stagnant, report.SlowMovingItems[0].ItemId);
        Assert.Null(report.SlowMovingItems[0].DaysOfStock);
        Assert.NotNull(report.SlowMovingItems[1].DaysOfStock);
    }

    [RequiresPostgresFact]
    public async Task MovementOutsideThePeriodIsExcluded()
    {
        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 5m, 100m);
        await PostAsync(item, InventoryTransactionType.Receipt, 100m);
        await PostAsync(item, InventoryTransactionType.Issue, 40m);

        var longAgo = new GetInventoryKpisQuery(new DateOnly(1990, 1, 1), new DateOnly(1990, 12, 31));
        var report = await RunAsync(longAgo);

        // No consumption in the window, so turnover is unmeasured -- but the stock is still on hand.
        Assert.Null(Kpi(report, "inventoryTurnover").Value);
        Assert.NotNull(Kpi(report, "stockValue").Value);
    }

    [RequiresPostgresFact]
    public async Task RefusesAPeriodThatEndsBeforeItStarts()
    {
        var result = await new GetInventoryKpisQueryHandler(_fixture.DbContext).Handle(
            new GetInventoryKpisQuery(new DateOnly(2026, 12, 31), new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kpi.InvalidPeriod", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task WarehouseFilterNarrowsEveryFigure()
    {
        var other = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var item = await ItemAsync("ITEM-A");
        await PriceAsync(item, 10m, 100m);
        await PostAsync(item, InventoryTransactionType.Receipt, 100m);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var report = await RunAsync(new GetInventoryKpisQuery(today.AddYears(-1), today, other.Id));

        // Everything sits in the first warehouse, so the second holds nothing.
        Assert.Null(Kpi(report, "stockValue").Value);
        Assert.Empty(report.SlowMovingItems);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
