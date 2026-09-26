using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// Costing end to end (spec §25): the projector maintains the average, the ledger row keeps the cost
/// it was posted at, and the valuation report prefers the maintained average over the old
/// last-receipt-price approximation.
///
/// The report used to describe itself as "an approximation, not true costing" because it valued
/// everything at the most recent purchase price — which §34 forbids. These tests are what makes
/// removing that disclaimer honest.
/// </summary>
public class StockValuationCostingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;

    public StockValuationCostingTests()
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

    private Guid CreateItem(string code)
    {
        var item = Item.Create(code, $"{code} Name", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        return item.Id;
    }

    private async Task<InventoryTransaction> ReceiveAsync(Guid itemId, decimal quantity, decimal unitCost)
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, _warehouseId, quantity);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await InventoryCostProjector.ReceiveAsync(_fixture.DbContext, tx, unitCost, "JOD", CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        return tx;
    }

    private async Task<InventoryTransaction> IssueAsync(Guid itemId, decimal quantity)
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Issue, itemId, _warehouseId, quantity);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        return tx;
    }

    // ---- The projector ---------------------------------------------------------------------------

    [Fact]
    public async Task AReceipt_StampsThePricePaidOnTheLedgerRow()
    {
        var itemId = CreateItem("ITM1");

        var tx = await ReceiveAsync(itemId, 100m, 2m);

        Assert.Equal(2m, tx.UnitCost);
        Assert.Equal(200m, tx.TotalCost);
        Assert.Equal(CostMethod.ReceiptCost, tx.CostMethod);
    }

    [Fact]
    public async Task AnIssue_IsValuedAtTheWeightedAverageRatherThanTheLatestPrice()
    {
        var itemId = CreateItem("ITM1");
        await ReceiveAsync(itemId, 100m, 2m);
        await ReceiveAsync(itemId, 100m, 4m);

        var issue = await IssueAsync(itemId, 10m);

        Assert.Equal(3m, issue.UnitCost);
        Assert.Equal(CostMethod.WeightedAverage, issue.CostMethod);
    }

    [Fact]
    public async Task ALaterPurchase_DoesNotChangeWhatAnEarlierIssueWasWorth()
    {
        // The §34 rule, and the reason the old report was wrong: it would have revalued this issue at
        // 10 the moment somebody bought the item at 10.
        var itemId = CreateItem("ITM1");
        await ReceiveAsync(itemId, 100m, 2m);
        var issue = await IssueAsync(itemId, 10m);

        await ReceiveAsync(itemId, 100m, 10m);

        Assert.Equal(2m, issue.UnitCost);
        Assert.Equal(20m, issue.TotalCost);
    }

    [Fact]
    public async Task AnItemNeverReceivedAtAPrice_LeavesItsMovementsUncosted()
    {
        // Null reads as "not known". Costing it at zero would understate the valuation in the one
        // direction nobody audits.
        var itemId = CreateItem("ITM1");
        await ReceiveAsync(itemId, 100m, 0m);

        var issue = await IssueAsync(itemId, 10m);

        Assert.Null(issue.UnitCost);
    }

    [Fact]
    public async Task AStatusMove_IsNotCosted()
    {
        // Quarantining stock does not change what it cost, and costing both legs would double-count.
        var itemId = CreateItem("ITM1");
        await ReceiveAsync(itemId, 100m, 2m);

        var hold = InventoryTransaction.Create(
            InventoryTransactionType.QuarantineIn, itemId, _warehouseId, 10m,
            stockStatus: StockStatus.Quarantine);

        _fixture.DbContext.InventoryTransactions.Add(hold);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, hold, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Null(hold.UnitCost);
    }

    [Fact]
    public async Task TheCostState_IsMaintainedPerWarehouseRatherThanGlobally()
    {
        var itemId = CreateItem("ITM1");
        var other = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(other);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        await ReceiveAsync(itemId, 100m, 2m);

        var otherTx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, other.Id, 100m);
        _fixture.DbContext.InventoryTransactions.Add(otherTx);
        await InventoryCostProjector.ReceiveAsync(_fixture.DbContext, otherTx, 8m, "JOD", CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(2m, await InventoryCostProjector.GetAverageAsync(
            _fixture.DbContext, itemId, _warehouseId, CancellationToken.None));
        Assert.Equal(8m, await InventoryCostProjector.GetAverageAsync(
            _fixture.DbContext, itemId, other.Id, CancellationToken.None));
    }

    [Fact]
    public async Task AnInternalTransfer_MovesValueBetweenWarehousesWithoutCreatingAny()
    {
        var itemId = CreateItem("ITM1");
        var other = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(other);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        await ReceiveAsync(itemId, 100m, 5m);

        var outLeg = InventoryTransaction.Create(
            InventoryTransactionType.TransferOut, itemId, _warehouseId, 40m);
        var inLeg = InventoryTransaction.Create(
            InventoryTransactionType.TransferIn, itemId, other.Id, 40m);

        _fixture.DbContext.InventoryTransactions.Add(outLeg);
        _fixture.DbContext.InventoryTransactions.Add(inLeg);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, outLeg, CancellationToken.None);
        await InventoryCostProjector.AbsorbAsync(
            _fixture.DbContext, inLeg, outLeg.UnitCost!.Value, "JOD", CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // Same cost on both sides, and no purchase cost was invented in the destination.
        Assert.Equal(5m, outLeg.UnitCost);
        Assert.Equal(5m, inLeg.UnitCost);
        Assert.Equal(5m, await InventoryCostProjector.GetAverageAsync(
            _fixture.DbContext, itemId, other.Id, CancellationToken.None));
    }

    // ---- The report ------------------------------------------------------------------------------

    [Fact]
    public async Task TheValuation_UsesTheMaintainedAverageAndNoLongerCallsItselfApproximate()
    {
        var itemId = CreateItem("ITM1");
        await ReceiveAsync(itemId, 100m, 2m);
        await ReceiveAsync(itemId, 100m, 4m);

        var result = await new GetStockValuationQueryHandler(_fixture.DbContext)
            .Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(3m, line.UnitCost);
        Assert.Equal(600m, line.EstimatedValue);
        Assert.Equal(CostMethod.WeightedAverage, line.CostMethod);
        Assert.False(result.Value.IsApproximate);
        Assert.Equal(1, result.Value.Summary.RowsOnWeightedAverage);
        Assert.Equal(0, result.Value.Summary.RowsOnLastReceiptPrice);
    }

    [Fact]
    public async Task AnUncostedItem_IsReportedAsUnknownRatherThanZero()
    {
        var itemId = CreateItem("ITM1");

        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, _warehouseId, 50m);
        _fixture.DbContext.InventoryTransactions.Add(tx);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var result = await new GetStockValuationQueryHandler(_fixture.DbContext)
            .Handle(new GetStockValuationQuery(null, null), CancellationToken.None);

        var line = Assert.Single(result.Value.Lines);
        Assert.False(line.HasKnownCost);
        Assert.Null(line.UnitCost);
        Assert.Null(line.EstimatedValue);
        Assert.Equal(0m, result.Value.Summary.TotalEstimatedValue);
    }

    public void Dispose() => _fixture.Dispose();
}
