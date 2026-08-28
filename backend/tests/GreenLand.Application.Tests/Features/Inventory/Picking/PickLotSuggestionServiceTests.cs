using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Picking;

/// <summary>
/// Covers the spec's "FEFO" and "Expiry Threshold" scenarios: the right batch is proposed, and the
/// ones that must never go out are refused.
/// </summary>
public class PickLotSuggestionServiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero));

    private readonly Guid _itemId;
    private readonly Guid _categoryId;
    private readonly Guid _warehouseId;

    public PickLotSuggestionServiceTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _categoryId = category.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PickLotSuggestionService Service() => new(_fixture.DbContext, _clock);

    /// <summary>Creates a lot and puts stock on hand against it in the given status.</summary>
    private async Task<StockLot> StockLotAsync(
        string lotNumber,
        DateOnly? expiryDate,
        decimal quantity,
        StockStatus status = StockStatus.Available,
        bool recallBlocked = false)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate);

        if (recallBlocked)
            lot.BlockForRecall();

        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity,
            stockLotId: lot.Id, stockStatus: status);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        return lot;
    }

    private async Task PolicyAsync(
        PickingStrategy strategy,
        int? minimumShelfLifeDays = null,
        bool blockBelowMinimum = false,
        Guid? categoryId = null)
    {
        var policy = PickingStrategyPolicy.Create(
            strategy, categoryId ?? _categoryId, _warehouseId,
            minimumShelfLifeDays: minimumShelfLifeDays,
            blockBelowMinimumShelfLife: blockBelowMinimum);

        _fixture.DbContext.PickingStrategyPolicies.Add(policy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<PickLotSuggestion> SuggestAsync(decimal quantity = 5m) =>
        Service().SuggestAsync(_itemId, _warehouseId, quantity, cancellationToken: CancellationToken.None);

    [Fact]
    public async Task Fefo_ProposesTheNearestExpiryFirst()
    {
        // Stocked in the wrong order deliberately, so ordering cannot pass by accident.
        await StockLotAsync("LOT-LATE", new DateOnly(2027, 12, 1), 10m);
        await StockLotAsync("LOT-SOON", new DateOnly(2026, 10, 1), 10m);
        await StockLotAsync("LOT-MID", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(PickingStrategy.Fefo, suggestion.Strategy);
        Assert.Equal(["LOT-SOON", "LOT-MID", "LOT-LATE"], suggestion.Lots.Select(l => l.LotNumber));
        Assert.Equal(1, suggestion.Lots[0].Rank);
    }

    [Fact]
    public async Task Fefo_SortsUndatedLotsLast()
    {
        await StockLotAsync("LOT-NONE", null, 10m);
        await StockLotAsync("LOT-DATED", new DateOnly(2027, 6, 1), 10m);

        var suggestion = await SuggestAsync();

        // Something that never expires has no urgency; putting it first would be actively wrong.
        Assert.Equal(["LOT-DATED", "LOT-NONE"], suggestion.Lots.Select(l => l.LotNumber));
    }

    [Fact]
    public async Task ExpiredLot_IsNeverProposed()
    {
        await StockLotAsync("LOT-EXPIRED", new DateOnly(2026, 1, 1), 10m);
        await StockLotAsync("LOT-GOOD", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(["LOT-GOOD"], suggestion.Lots.Select(l => l.LotNumber));
        Assert.Contains(suggestion.Ineligible, l => l.LotNumber == "LOT-EXPIRED" && l.Reason == LotIneligibilityReason.Expired);
    }

    [Fact]
    public async Task RecallBlockedLot_IsNeverProposed()
    {
        await StockLotAsync("LOT-RECALLED", new DateOnly(2026, 9, 1), 10m, recallBlocked: true);
        await StockLotAsync("LOT-GOOD", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        // The recalled lot expires sooner, so FEFO would rank it first if the block were ignored.
        Assert.Equal(["LOT-GOOD"], suggestion.Lots.Select(l => l.LotNumber));
        Assert.Contains(suggestion.Ineligible, l => l.LotNumber == "LOT-RECALLED" && l.Reason == LotIneligibilityReason.RecallBlocked);
    }

    [Fact]
    public async Task QuarantinedStock_IsNeverProposed()
    {
        await StockLotAsync("LOT-QUARANTINE", new DateOnly(2026, 9, 1), 10m, StockStatus.Quarantine);
        await StockLotAsync("LOT-GOOD", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(["LOT-GOOD"], suggestion.Lots.Select(l => l.LotNumber));
        Assert.Contains(suggestion.Ineligible, l => l.Reason == LotIneligibilityReason.NotAvailableStatus);
    }

    [Fact]
    public async Task PendingInspectionStock_IsNeverProposed()
    {
        // Received but not yet cleared by quality (P54/P55): on hand, but not the store's to give.
        await StockLotAsync("LOT-PENDING", new DateOnly(2026, 9, 1), 10m, StockStatus.PendingInspection);

        var suggestion = await SuggestAsync();

        Assert.Empty(suggestion.Lots);
        Assert.Contains(suggestion.Ineligible, l => l.Reason == LotIneligibilityReason.NotAvailableStatus);
    }

    [Fact]
    public async Task MinimumShelfLife_BelowThresholdIsFlaggedWhenPolicyOnlyWarns()
    {
        await PolicyAsync(PickingStrategy.Fefo, minimumShelfLifeDays: 90, blockBelowMinimum: false);

        // 34 days left against a 90-day requirement.
        await StockLotAsync("LOT-SHORT", new DateOnly(2026, 10, 1), 10m);

        var suggestion = await SuggestAsync();

        var lot = Assert.Single(suggestion.Lots);
        Assert.Equal("LOT-SHORT", lot.LotNumber);
        Assert.True(lot.BelowMinimumShelfLife);
    }

    [Fact]
    public async Task MinimumShelfLife_BelowThresholdIsExcludedWhenPolicyBlocks()
    {
        await PolicyAsync(PickingStrategy.Fefo, minimumShelfLifeDays: 90, blockBelowMinimum: true);

        await StockLotAsync("LOT-SHORT", new DateOnly(2026, 10, 1), 10m);
        await StockLotAsync("LOT-LONG", new DateOnly(2027, 6, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(["LOT-LONG"], suggestion.Lots.Select(l => l.LotNumber));
        Assert.Contains(suggestion.Ineligible,
            l => l.LotNumber == "LOT-SHORT" && l.Reason == LotIneligibilityReason.BelowMinimumShelfLife);
    }

    [Fact]
    public async Task Fifo_ProposesTheOldestReceiptFirst()
    {
        await PolicyAsync(PickingStrategy.Fifo);

        // Received first but expiring later: FEFO would rank it second, FIFO ranks it first.
        var first = await StockLotAsync("LOT-OLD", new DateOnly(2027, 12, 1), 10m);
        _clock.UtcNow = _clock.UtcNow.AddDays(1);
        await StockLotAsync("LOT-NEW", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(PickingStrategy.Fifo, suggestion.Strategy);
        Assert.Equal(first.Id, suggestion.Lots[0].StockLotId);
    }

    [Fact]
    public async Task MostSpecificPolicyWins()
    {
        // A broad category-only policy says FIFO; a narrower category-plus-warehouse one says FEFO.
        var broad = PickingStrategyPolicy.Create(PickingStrategy.Fifo, _categoryId);
        var narrow = PickingStrategyPolicy.Create(PickingStrategy.Fefo, _categoryId, _warehouseId);

        _fixture.DbContext.PickingStrategyPolicies.Add(broad);
        _fixture.DbContext.PickingStrategyPolicies.Add(narrow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockLotAsync("LOT-A", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(PickingStrategy.Fefo, suggestion.Strategy);
    }

    [Fact]
    public async Task NoPolicy_FallsBackToFefo()
    {
        await StockLotAsync("LOT-A", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(PickingStrategy.Fefo, suggestion.Strategy);
        Assert.Null(suggestion.MinimumShelfLifeDays);
    }

    [Fact]
    public async Task InactivePolicy_IsIgnored()
    {
        var policy = PickingStrategyPolicy.Create(PickingStrategy.Fifo, _categoryId, _warehouseId);
        policy.Deactivate();

        _fixture.DbContext.PickingStrategyPolicies.Add(policy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockLotAsync("LOT-A", new DateOnly(2027, 1, 1), 10m);

        var suggestion = await SuggestAsync();

        Assert.Equal(PickingStrategy.Fefo, suggestion.Strategy);
    }

    [Fact]
    public async Task Suggestion_ReportsWhenEligibleStockCannotCoverTheRequest()
    {
        await StockLotAsync("LOT-A", new DateOnly(2027, 1, 1), 3m);
        await StockLotAsync("LOT-EXPIRED", new DateOnly(2026, 1, 1), 100m);

        var suggestion = await SuggestAsync(quantity: 10m);

        // Plenty on the shelf, but almost none of it usable.
        Assert.True(suggestion.IsShort);
        Assert.Equal(3m, suggestion.CoveredQuantity);
    }

    [Fact]
    public async Task CallerSuppliedMinimumShelfLife_OverridesThePolicy()
    {
        await PolicyAsync(PickingStrategy.Fefo, minimumShelfLifeDays: 10);

        await StockLotAsync("LOT-SHORT", new DateOnly(2026, 10, 1), 10m);

        // A destination needing 200 days of cover asks for it explicitly.
        var suggestion = await Service().SuggestAsync(
            _itemId, _warehouseId, 5m, minimumShelfLifeDaysOverride: 200, cancellationToken: CancellationToken.None);

        Assert.Equal(200, suggestion.MinimumShelfLifeDays);
        Assert.True(suggestion.Lots.Single().BelowMinimumShelfLife);
    }

    public void Dispose() => _fixture.Dispose();
}
