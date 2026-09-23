using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// Facility isolation for the inventory lists, on the ledger list as the representative: it is the
/// widest list (every movement) and the shape every other list copies -- filter through the
/// warehouse, never a facility column of its own. The transfer list is here too because it is the
/// one shape that differs: a document with two warehouses belongs to both sites.
/// </summary>
public class InventoryListFacilityScopeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _gamma = Guid.NewGuid();
    private readonly Guid _alphaStoreId;
    private readonly Guid _betaStoreId;

    public InventoryListFacilityScopeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM-1", "Item", category.Id, uom.Id);

        var alphaStore = Warehouse.Create("WH-A", "Alpha store", facilityId: _alpha);
        var betaStore = Warehouse.Create("WH-B", "Beta store", facilityId: _beta);
        var gammaStore = Warehouse.Create("WH-C", "Gamma store", facilityId: _gamma);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.AddRange(alphaStore, betaStore, gammaStore);

        _fixture.DbContext.InventoryTransactions.AddRange(
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, alphaStore.Id, 10m, stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, betaStore.Id, 7m, stockStatus: StockStatus.Available));

        // Alpha -> Beta, and Beta -> Gamma: alpha touches one, beta touches both, gamma one.
        _fixture.DbContext.WarehouseTransfers.AddRange(
            WarehouseTransfer.Create(id => $"WT-A-{id.ToString()[^4..]}", alphaStore.Id, betaStore.Id),
            WarehouseTransfer.Create(id => $"WT-B-{id.ToString()[^4..]}", betaStore.Id, gammaStore.Id));

        _fixture.DbContext.SaveChanges();

        _alphaStoreId = alphaStore.Id;
        _betaStoreId = betaStore.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Through the behaviour, not straight at the handler: the pipeline is where the caller's facility is forced onto the request.</summary>
    private async Task<Result<CursorPagedResult<InventoryTransactionDto>>> LedgerAsync(ListInventoryTransactionsQuery query)
    {
        var behavior = new FacilityScopeBehavior<ListInventoryTransactionsQuery, Result<CursorPagedResult<InventoryTransactionDto>>>(_scope);
        var handler = new ListInventoryTransactionsQueryHandler(_fixture.DbContext);

        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    private async Task<Result<CursorPagedResult<WarehouseTransferSummaryDto>>> TransfersAsync(ListWarehouseTransfersQuery query)
    {
        var behavior = new FacilityScopeBehavior<ListWarehouseTransfersQuery, Result<CursorPagedResult<WarehouseTransferSummaryDto>>>(_scope);
        var handler = new ListWarehouseTransfersQueryHandler(_fixture.DbContext);

        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    [Fact]
    public async Task UnrestrictedCaller_SeesEveryFacilitysMovements()
    {
        _scope.RestrictedFacilityId = null;

        var result = await LedgerAsync(new ListInventoryTransactionsQuery(null, null, null));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Items, t => t.WarehouseId == _alphaStoreId);
        Assert.Contains(result.Value.Items, t => t.WarehouseId == _betaStoreId);
    }

    [Fact]
    public async Task RestrictedCaller_SeesOnlyTheirOwnFacilitysMovements()
    {
        _scope.RestrictedFacilityId = _alpha;

        var result = await LedgerAsync(new ListInventoryTransactionsQuery(null, null, null));

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Items, t => t.WarehouseId == _alphaStoreId);
        Assert.DoesNotContain(result.Value.Items, t => t.WarehouseId == _betaStoreId);
    }

    [Fact]
    public async Task RestrictedCaller_AskingForAnotherFacility_StillSeesOnlyTheirOwn()
    {
        _scope.RestrictedFacilityId = _alpha;

        var result = await LedgerAsync(new ListInventoryTransactionsQuery(null, null, null) { FacilityId = _beta });

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Items, t => t.WarehouseId == _alphaStoreId);
        Assert.DoesNotContain(result.Value.Items, t => t.WarehouseId == _betaStoreId);
    }

    [Fact]
    public async Task RestrictedCaller_AskingForAWarehouseOutsideTheirFacility_GetsNothing()
    {
        // The explicit warehouse filter narrows within the facility; it cannot reach past it.
        _scope.RestrictedFacilityId = _alpha;

        var result = await LedgerAsync(new ListInventoryTransactionsQuery(null, _betaStoreId, null));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task ATransfer_IsVisibleToBothTheSendingAndTheReceivingFacility()
    {
        _scope.RestrictedFacilityId = _beta;
        var beta = await TransfersAsync(new ListWarehouseTransfersQuery(null, null, null));
        Assert.Equal(2, beta.Value.Items.Count);

        _scope.RestrictedFacilityId = _gamma;
        var gamma = await TransfersAsync(new ListWarehouseTransfersQuery(null, null, null));
        var only = Assert.Single(gamma.Value.Items);
        Assert.Equal("Gamma store", only.DestinationWarehouseName);
    }

    [Fact]
    public void EveryInventoryListQuery_HasDecidedItsFacilityScope()
    {
        // The guard that made this work necessary: FacilityScopeBehavior is opt-in by marker interface,
        // and a list that forgets the marker shows the whole estate to a facility-bound user. There is
        // no exemption set: every List*Query under Features.Inventory declares itself either
        // facility-scoped or facility-agnostic (master data, or deliberately estate-wide), and a new
        // list that declares neither fails here.
        var lists = typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory.", StringComparison.Ordinal) == true)
            .Where(t => t.Name.StartsWith("List", StringComparison.Ordinal) && t.Name.EndsWith("Query", StringComparison.Ordinal))
            .ToList();

        var undecided = lists
            .Where(t => !typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t) && !typeof(IFacilityAgnosticQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();
        var both = lists
            .Where(t => typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t) && typeof(IFacilityAgnosticQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(undecided.Count == 0, "Inventory list queries that decide neither scoped nor agnostic: " + string.Join(", ", undecided));
        Assert.True(both.Count == 0, "Inventory list queries claiming both: " + string.Join(", ", both));
        Assert.True(lists.Count >= 45, $"expected the full set of inventory lists to be scanned, found {lists.Count}");
    }

    private async Task<TResult> ScopedAsync<TQuery, TResult>(TQuery query, IRequestHandler<TQuery, TResult> handler)
        where TQuery : IRequest<TResult>
        where TResult : Result
    {
        var behavior = new FacilityScopeBehavior<TQuery, TResult>(_scope);
        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    // ---- HIS-040: the ledger, dashboard, report and location reads that named a warehouse unscoped ----

    [Fact]
    public async Task RestrictedCaller_StockOverview_ShowsOnlyTheirOwnWarehouses()
    {
        _scope.RestrictedFacilityId = _alpha;

        var mine = await ScopedAsync(new GetStockOverviewQuery(null, null), new GetStockOverviewQueryHandler(_fixture.DbContext));
        var theirs = await ScopedAsync(new GetStockOverviewQuery(null, _betaStoreId), new GetStockOverviewQueryHandler(_fixture.DbContext));

        Assert.True(mine.IsSuccess);
        Assert.Equal([_alphaStoreId], mine.Value.Select(l => l.WarehouseId).Distinct());
        // Naming the other site's warehouse outright yields nothing, not that site's stock.
        Assert.True(theirs.IsSuccess);
        Assert.Empty(theirs.Value);
    }

    [Fact]
    public async Task RestrictedCaller_StockBalanceOfAnotherFacilitysWarehouse_IsNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;
        var itemId = _fixture.DbContext.Items.Select(i => i.Id).Single();

        var mine = await ScopedAsync(new GetStockBalanceQuery(itemId, _alphaStoreId), new GetStockBalanceQueryHandler(_fixture.DbContext));
        var theirs = await ScopedAsync(new GetStockBalanceQuery(itemId, _betaStoreId), new GetStockBalanceQueryHandler(_fixture.DbContext));

        Assert.True(mine.IsSuccess);
        Assert.Equal(10m, mine.Value.QuantityOnHand);
        Assert.True(theirs.IsFailure);
        Assert.Equal("Warehouse.NotFound", theirs.FirstError.Code);
    }

    [Fact]
    public async Task RestrictedCaller_ExpiringStock_IsTheirOwnFacilitysOnly()
    {
        var itemId = _fixture.DbContext.Items.Select(i => i.Id).Single();
        var soon = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);
        _fixture.DbContext.InventoryTransactions.AddRange(
            InventoryTransaction.Create(InventoryTransactionType.Receipt, itemId, _alphaStoreId, 3m, lotNumber: "A-LOT", expiryDate: soon, stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Receipt, itemId, _betaStoreId, 4m, lotNumber: "B-LOT", expiryDate: soon, stockStatus: StockStatus.Available));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _scope.RestrictedFacilityId = _beta;
        var result = await ScopedAsync(new GetExpiringStockQuery(null), new GetExpiringStockQueryHandler(_fixture.DbContext));

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal("B-LOT", line.LotNumber);
    }

    [Fact]
    public async Task RestrictedCaller_WarehouseLocationsOfAnotherFacility_AreNotFound()
    {
        _fixture.DbContext.WarehouseLocations.Add(WarehouseLocation.Create(_betaStoreId, "BIN-B1", "Bin B1", level: StorageLocationLevel.Bin));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _scope.RestrictedFacilityId = _alpha;
        var theirs = await ScopedAsync(new ListWarehouseLocationsQuery(_betaStoreId), new ListWarehouseLocationsQueryHandler(_fixture.DbContext));

        _scope.RestrictedFacilityId = _beta;
        var mine = await ScopedAsync(new ListWarehouseLocationsQuery(_betaStoreId), new ListWarehouseLocationsQueryHandler(_fixture.DbContext));

        Assert.True(theirs.IsFailure);
        Assert.Equal("Warehouse.NotFound", theirs.FirstError.Code);
        Assert.True(mine.IsSuccess);
        Assert.Single(mine.Value);
    }

    [Fact]
    public void EveryWarehouseBearingInventoryQuery_IsFacilityScoped()
    {
        // The second door HIS-040 closed: a query that takes a WarehouseId reads one site's stock by
        // construction, and ten of them -- balances, availability, overview, expiry, shortages,
        // consumption, issues, putaway, bin lists -- carried no scope at all, so a facility-bound user
        // could name any warehouse. No exemption set: naming a warehouse means being scoped.
        var unscoped = InventoryRequests()
            .Where(t => t.Name.EndsWith("Query", StringComparison.Ordinal))
            .Where(t => t.GetProperties().Any(p => p.Name is "WarehouseId" or "SourceWarehouseId" or "SupplyingWarehouseId"))
            .Where(t => !typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.True(unscoped.Count == 0, "Warehouse-bearing inventory queries with no facility scope: " + string.Join(", ", unscoped));
    }

    [Fact]
    public void EveryInventoryRequest_CarriesAPermission()
    {
        // GetExpiringStockQuery was the one inventory request without IRequirePermission, so
        // AuthorizationBehavior waved every signed-in user through to every warehouse's expiry. The
        // only requests allowed to carry none are the two the hosted services send with no caller at
        // all, and those say so with ISystemDispatchedRequest.
        var unguarded = InventoryRequests()
            .Where(t => !typeof(IRequirePermission).IsAssignableFrom(t) && !typeof(ISystemDispatchedRequest).IsAssignableFrom(t))
            .Select(t => t.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.True(unguarded.Count == 0, "Inventory requests with no permission marker: " + string.Join(", ", unguarded));
    }

    /// <summary>Every MediatR request type under Features.Inventory -- commands and queries alike.</summary>
    private static List<Type> InventoryRequests() =>
        typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsNested: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory", StringComparison.Ordinal) == true)
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();

    public void Dispose() => _fixture.Dispose();
}
