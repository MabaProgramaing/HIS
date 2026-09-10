using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// Facility isolation for inventory reporting.
///
/// The mechanism existed and did nothing here: FacilityScopeBehavior is opt-in by marker interface
/// and not one inventory query implemented it, so every inventory report returned the whole estate
/// to every caller. These prove the two halves that matter — that a restricted caller is confined,
/// and that they cannot widen their own reach by asking for a facility they do not hold.
///
/// Scoping runs through the warehouse rather than a facility column on the transaction: the ledger
/// is the single source of truth, and a facility copied onto every movement would be a second one to
/// keep in step.
/// </summary>
public class StockValuationFacilityScopeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _alphaItemId;
    private readonly Guid _betaItemId;

    public StockValuationFacilityScopeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var alphaItem = Item.Create("ALPHA-1", "Alpha item", category.Id, uom.Id);
        var betaItem = Item.Create("BETA-1", "Beta item", category.Id, uom.Id);

        var alphaStore = Warehouse.Create("WH-A", "Alpha store", facilityId: _alpha);
        var betaStore = Warehouse.Create("WH-B", "Beta store", facilityId: _beta);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(alphaItem, betaItem);
        _fixture.DbContext.Warehouses.AddRange(alphaStore, betaStore);
        _fixture.DbContext.SaveChanges();

        _alphaItemId = alphaItem.Id;
        _betaItemId = betaItem.Id;

        StockOnHand(alphaItem.Id, alphaStore.Id, 10m);
        StockOnHand(betaItem.Id, betaStore.Id, 7m);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void StockOnHand(Guid itemId, Guid warehouseId, decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, warehouseId, quantity, stockStatus: StockStatus.Available);

        _fixture.DbContext.InventoryTransactions.Add(receipt);
        StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None).GetAwaiter().GetResult();
        _fixture.DbContext.SaveChanges();
    }

    /// <summary>
    /// Runs the query through the behaviour rather than straight at the handler. Calling the handler
    /// directly would skip the very thing under test — the pipeline is where the caller's facility is
    /// forced onto the request.
    /// </summary>
    private async Task<Result<StockValuationReportDto>> RunAsync(GetStockValuationQuery query)
    {
        var behavior = new FacilityScopeBehavior<GetStockValuationQuery, Result<StockValuationReportDto>>(_scope);
        var handler = new GetStockValuationQueryHandler(_fixture.DbContext);

        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    [Fact]
    public async Task UnrestrictedCaller_SeesEveryFacility()
    {
        _scope.RestrictedFacilityId = null;

        var result = await RunAsync(new GetStockValuationQuery(null, null));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Lines, l => l.ItemId == _alphaItemId);
        Assert.Contains(result.Value.Lines, l => l.ItemId == _betaItemId);
    }

    [Fact]
    public async Task RestrictedCaller_SeesOnlyTheirOwnFacility()
    {
        _scope.RestrictedFacilityId = _alpha;

        var result = await RunAsync(new GetStockValuationQuery(null, null));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Lines, l => l.ItemId == _alphaItemId);
        Assert.DoesNotContain(result.Value.Lines, l => l.ItemId == _betaItemId);
    }

    /// <summary>
    /// The point of correcting the request in the pipeline rather than trusting it: asking for someone
    /// else's facility must not widen your reach.
    /// </summary>
    [Fact]
    public async Task RestrictedCaller_AskingForAnotherFacility_StillSeesOnlyTheirOwn()
    {
        _scope.RestrictedFacilityId = _alpha;

        var result = await RunAsync(new GetStockValuationQuery(null, null, FacilityId: _beta));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Lines, l => l.ItemId == _alphaItemId);
        Assert.DoesNotContain(result.Value.Lines, l => l.ItemId == _betaItemId);
    }

    /// <summary>
    /// Inventory asks about its own permission, not HR's. A storekeeper's reach should not be decided
    /// by whether they happen to hold an HR reporting right.
    /// </summary>
    [Fact]
    public async Task Scoping_AsksAboutInventorysOwnCrossFacilityPermission()
    {
        await RunAsync(new GetStockValuationQuery(null, null));

        Assert.Equal("inventory:reports:cross-facility:read", _scope.LastCrossFacilityPermissionCode);
    }

    public void Dispose() => _fixture.Dispose();
}
