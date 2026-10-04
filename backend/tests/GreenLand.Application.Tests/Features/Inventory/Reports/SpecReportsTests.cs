using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// The four §38 reports that had no implementation: Stock Aging, Inventory Turnover, Purchase
/// Analysis and Open Commitments.
/// </summary>
public class SpecReportsTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _itemId;

    public SpecReportsTests()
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

        var item = Item.Create("ITM1", "Item One", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
        _itemId = item.Id;
    }

    private void SeedBalance(decimal quantity) =>
        SeedBalanceFor(_itemId, quantity);

    private void SeedBalanceFor(Guid itemId, decimal quantity)
    {
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            itemId, _warehouseId, null, null, StockStatus.Available, quantity));

        _fixture.DbContext.SaveChanges();
    }

    private void SeedIssue(decimal quantity)
    {
        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, quantity));

        _fixture.DbContext.SaveChanges();
    }

    private PurchaseOrder SeedApprovedOrder(decimal quantity, decimal? unitCost, decimal received = 0m)
    {
        var order = PurchaseOrder.Create(_ => $"PO-{Guid.NewGuid():N}"[..10], _supplierId, _warehouseId);
        order.AddLine(_itemId, quantity, unitCost: unitCost);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        if (received > 0)
            order.RecordReceipt(order.Lines.First().Id, received);

        _fixture.DbContext.PurchaseOrders.Add(order);
        _fixture.DbContext.SaveChanges();
        return order;
    }

    // ---- Stock Aging ------------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task StockAging_ValuesStockAtTheMaintainedAverage()
    {
        SeedBalance(100m);

        var tx = InventoryTransaction.Create(InventoryTransactionType.Receipt, _itemId, _warehouseId, 100m);
        _fixture.DbContext.InventoryTransactions.Add(tx);
        await InventoryCostProjector.ReceiveAsync(_fixture.DbContext, tx, 2m, "JOD", CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var result = await new GetStockAgingQueryHandler(_fixture.DbContext)
            .Handle(new GetStockAgingQuery(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(2m, line.UnitCost);
        Assert.Equal(200m, line.TotalValue);
    }

    [RequiresPostgresFact]
    public async Task StockAging_PutsFreshStockInTheYoungestBucket()
    {
        SeedBalance(50m);
        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, 50m));
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var result = await new GetStockAgingQueryHandler(_fixture.DbContext)
            .Handle(new GetStockAgingQuery(null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(50m, line.Buckets.Single(b => b.Label == "0-30").Quantity);
    }

    [RequiresPostgresFact]
    public async Task StockAging_AgesQuantityNoReceiptExplainsIntoTheOldestBucket()
    {
        // An opening balance loaded before the ledger, or a positive adjustment. Dropping it would
        // hide exactly the stock an aging report exists to surface.
        SeedBalance(80m);

        var result = await new GetStockAgingQueryHandler(_fixture.DbContext)
            .Handle(new GetStockAgingQuery(null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(80m, line.Buckets.Single(b => b.Label == "365+").Quantity);
    }

    [RequiresPostgresFact]
    public async Task StockAging_ReportsUnknownValueRatherThanZeroForUncostedStock()
    {
        SeedBalance(80m);

        var result = await new GetStockAgingQueryHandler(_fixture.DbContext)
            .Handle(new GetStockAgingQuery(null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Null(line.UnitCost);
        Assert.Null(line.TotalValue);
        Assert.Equal(0m, result.Value.TotalValue);
    }

    // ---- Inventory Turnover -----------------------------------------------------------------------

    private static (DateOnly Start, DateOnly End) ThisMonth()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return (today.AddDays(-30), today.AddDays(1));
    }

    [RequiresPostgresFact]
    public async Task Turnover_IsConsumptionOverAverageStockHeld()
    {
        SeedBalance(50m);
        SeedIssue(100m);

        var (start, end) = ThisMonth();
        var result = await new GetInventoryTurnoverQueryHandler(_fixture.DbContext)
            .Handle(new GetInventoryTurnoverQuery(null, start, end), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(100m, line.ConsumedQuantity);
        Assert.Equal(2m, line.TurnoverRatio);
    }

    [RequiresPostgresFact]
    public async Task Turnover_IsNullRatherThanZeroWhenNothingWasStocked()
    {
        // "Not stocked" and "stocked but never moved" are different findings; reporting both as zero
        // would let dead stock hide among items the hospital simply does not carry.
        SeedIssue(10m);

        var (start, end) = ThisMonth();
        var result = await new GetInventoryTurnoverQueryHandler(_fixture.DbContext)
            .Handle(new GetInventoryTurnoverQuery(null, start, end), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Null(line.TurnoverRatio);
    }

    [RequiresPostgresFact]
    public async Task Turnover_ReportsZeroForStockThatNeverMoved()
    {
        SeedBalance(50m);

        var (start, end) = ThisMonth();
        var result = await new GetInventoryTurnoverQueryHandler(_fixture.DbContext)
            .Handle(new GetInventoryTurnoverQuery(null, start, end), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(0m, line.TurnoverRatio);
        Assert.Null(line.DaysOfStockRemaining);
    }

    [RequiresPostgresFact]
    public async Task Turnover_RejectsAPeriodThatEndsBeforeItStarts()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var result = await new GetInventoryTurnoverQueryHandler(_fixture.DbContext)
            .Handle(new GetInventoryTurnoverQuery(null, today, today.AddDays(-5)), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    // ---- Purchase Analysis ------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task PurchaseAnalysis_TotalsValueBySupplier()
    {
        SeedApprovedOrder(100m, 2.5m);

        var (start, end) = ThisMonth();
        var result = await new GetPurchaseAnalysisQueryHandler(_fixture.DbContext)
            .Handle(new GetPurchaseAnalysisQuery(start, end, null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(250m, line.TotalValue);
        Assert.Equal(2.5m, line.AverageUnitPrice);
        Assert.Equal(1, line.OrderCount);
    }

    [RequiresPostgresFact]
    public async Task PurchaseAnalysis_WeightsTheAveragePriceByQuantity()
    {
        // A single large line should move the average more than a small one; a plain mean of the
        // unit prices would treat a 10-unit order and a 1000-unit order as equally informative.
        SeedApprovedOrder(900m, 1m);
        SeedApprovedOrder(100m, 11m);

        var (start, end) = ThisMonth();
        var result = await new GetPurchaseAnalysisQueryHandler(_fixture.DbContext)
            .Handle(new GetPurchaseAnalysisQuery(start, end, null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(2m, line.AverageUnitPrice);
    }

    [RequiresPostgresFact]
    public async Task PurchaseAnalysis_ReportsNoAveragePriceWhenNoLineWasPriced()
    {
        SeedApprovedOrder(100m, null);

        var (start, end) = ThisMonth();
        var result = await new GetPurchaseAnalysisQueryHandler(_fixture.DbContext)
            .Handle(new GetPurchaseAnalysisQuery(start, end, null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Null(line.AverageUnitPrice);
        Assert.Equal(0m, line.TotalValue);
    }

    // ---- Open Commitments -------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task OpenCommitments_ReportsWhatHasNotArrived()
    {
        SeedApprovedOrder(100m, 2m, received: 30m);

        var result = await new GetOpenCommitmentsQueryHandler(_fixture.DbContext)
            .Handle(new GetOpenCommitmentsQuery(null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(70m, line.RemainingQuantity);
        Assert.Equal(140m, line.RemainingValue);
        Assert.Equal(1, result.Value.OpenPurchaseOrderCount);
    }

    [RequiresPostgresFact]
    public async Task OpenCommitments_ExcludesAFullyReceivedLine()
    {
        SeedApprovedOrder(100m, 2m, received: 100m);

        var result = await new GetOpenCommitmentsQueryHandler(_fixture.DbContext)
            .Handle(new GetOpenCommitmentsQuery(null), CancellationToken.None);

        Assert.Empty(result.Value.Lines);
    }

    [RequiresPostgresFact]
    public async Task OpenCommitments_ExcludesADraftOrder()
    {
        // Nothing is committed until the order is approved.
        var order = PurchaseOrder.Create(_ => "PO-DRAFT", _supplierId, _warehouseId);
        order.AddLine(_itemId, 100m, unitCost: 2m);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var result = await new GetOpenCommitmentsQueryHandler(_fixture.DbContext)
            .Handle(new GetOpenCommitmentsQuery(null), CancellationToken.None);

        Assert.Empty(result.Value.Lines);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
