using GreenLand.Application.Features.Inventory.Replenishment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Replenishment;

/// <summary>
/// The §19.2 planning inputs, each proven to actually change the answer. A planner is told the
/// recommendation accounts for lead time, open orders and reservations; these tests are what makes
/// that claim true rather than decorative.
/// </summary>
public class ReplenishmentPlannerTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _itemId;

    public ReplenishmentPlannerTests()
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

    private void SeedParLevel(decimal reorderPoint = 30m, decimal par = 100m, decimal? safetyStock = 10m)
    {
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(
            _itemId, _warehouseId, reorderPoint, par, safetyStock: safetyStock));

        _fixture.DbContext.SaveChanges();
    }

    private void SeedStock(decimal quantity, StockStatus status = StockStatus.Available)
    {
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            _itemId, _warehouseId, null, null, status, quantity));

        _fixture.DbContext.SaveChanges();
    }

    private void SeedLeadTime(int days)
    {
        _fixture.DbContext.SupplierItems.Add(SupplierItem.Create(
            _supplierId, _itemId, leadTimeDays: days, isApproved: true, isPreferred: true));

        _fixture.DbContext.SaveChanges();
    }

    private Task<IReadOnlyList<ReplenishmentPlanner.PlannedSuggestion>> PlanAsync() =>
        ReplenishmentPlanner.PlanAsync(_fixture.DbContext, _warehouseId, CancellationToken.None);

    // ---- §19.1 the basic rule ---------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task StockAboveTheReorderPoint_ProducesNoSuggestion()
    {
        SeedParLevel();
        SeedStock(90m);

        Assert.Empty(await PlanAsync());
    }

    [RequiresPostgresFact]
    public async Task StockAtTheReorderPoint_ProducesASuggestion()
    {
        // At or below, per §19.1 -- not strictly below.
        SeedParLevel();
        SeedStock(30m);

        Assert.Single(await PlanAsync());
    }

    [RequiresPostgresFact]
    public async Task TheSuggestion_RestoresTheTargetLevel()
    {
        SeedParLevel(par: 100m);
        SeedStock(20m);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(80m, suggestion.SuggestedQuantity);
    }

    [RequiresPostgresFact]
    public async Task AnInactiveParLevel_IsIgnored()
    {
        var par = StockParLevel.Create(_itemId, _warehouseId, 30m, 100m);
        par.Deactivate();
        _fixture.DbContext.StockParLevels.Add(par);
        _fixture.DbContext.SaveChanges();
        SeedStock(5m);

        Assert.Empty(await PlanAsync());
    }

    // ---- §19.2 the planning inputs ----------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task ReservedStock_CountsAgainstAvailabilityRatherThanTowardsIt()
    {
        // 50 on hand looks comfortable against a reorder point of 30, but 30 of it is spoken for.
        SeedParLevel(reorderPoint: 30m, par: 100m);
        SeedStock(50m);
        SeedStock(30m, StockStatus.Reserved);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(30m, suggestion.ReservedQuantity);
        Assert.Equal(80m, suggestion.SuggestedQuantity);
    }

    [RequiresPostgresFact]
    public async Task QuantityAlreadyOnOrder_IsDeductedSoTheSameNeedIsNotOrderedTwice()
    {
        SeedParLevel(par: 100m);
        SeedStock(20m);

        var order = PurchaseOrder.Create(_ => "PO-1", _supplierId, _warehouseId);
        order.AddLine(_itemId, 50m);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(50m, suggestion.OnOrderQuantity);
        Assert.Equal(30m, suggestion.SuggestedQuantity);
    }

    [RequiresPostgresFact]
    public async Task EnoughAlreadyOnOrder_SuppressesTheSuggestionEntirely()
    {
        SeedParLevel(par: 100m);
        SeedStock(20m);

        var order = PurchaseOrder.Create(_ => "PO-1", _supplierId, _warehouseId);
        order.AddLine(_itemId, 200m);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Empty(await PlanAsync());
    }

    [RequiresPostgresFact]
    public async Task ADraftPurchaseOrder_DoesNotCountAsOnOrder()
    {
        // Nothing is on its way until the order is approved; treating a draft as supply would leave
        // the ward short.
        SeedParLevel(par: 100m);
        SeedStock(20m);

        var order = PurchaseOrder.Create(_ => "PO-1", _supplierId, _warehouseId);
        order.AddLine(_itemId, 200m);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(0m, suggestion.OnOrderQuantity);
    }

    [RequiresPostgresFact]
    public async Task LeadTimeDemand_IncreasesTheQuantityByWhatWillBeUsedWhileWaiting()
    {
        SeedParLevel(par: 100m);
        SeedStock(20m);
        SeedLeadTime(10);

        // 90 issued over the 90-day window is one unit a day, so ten days of lead time is ten units.
        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 90m));
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(10, suggestion.LeadTimeDays);
        Assert.Equal(1m, suggestion.AverageDailyConsumption);
        Assert.Equal(10m, suggestion.LeadTimeDemand);
        Assert.Equal(90m, suggestion.SuggestedQuantity);
    }

    [RequiresPostgresFact]
    public async Task WithNoRecordedLeadTime_TheSuggestionSaysSoRatherThanGuessing()
    {
        SeedParLevel(par: 100m);
        SeedStock(20m);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Null(suggestion.LeadTimeDays);
        Assert.Equal(0m, suggestion.LeadTimeDemand);
    }

    [RequiresPostgresFact]
    public async Task ATransferOut_IsNotCountedAsConsumption()
    {
        // Moving stock to another store is not the hospital using it, and counting it would inflate
        // the average and over-order.
        SeedParLevel(par: 100m);
        SeedStock(20m);
        SeedLeadTime(10);

        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.TransferOut, _itemId, _warehouseId, 900m));
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var suggestion = Assert.Single(await PlanAsync());

        Assert.Equal(0m, suggestion.AverageDailyConsumption);
    }

    [RequiresPostgresFact]
    public async Task TheSuggestion_CarriesEveryInputItUsed()
    {
        SeedParLevel(reorderPoint: 30m, par: 100m, safetyStock: 25m);
        SeedStock(20m);
        SeedLeadTime(7);

        var suggestion = Assert.Single(await PlanAsync());

        // §19.3: transparent enough for a planner to understand the recommendation.
        Assert.Equal(20m, suggestion.QuantityOnHand);
        Assert.Equal(30m, suggestion.ReorderPoint);
        Assert.Equal(100m, suggestion.ParQuantity);
        Assert.Equal(25m, suggestion.SafetyStock);
        Assert.Equal(7, suggestion.LeadTimeDays);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
