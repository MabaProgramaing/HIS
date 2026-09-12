using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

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
    public void EveryInventoryListQuery_IsFacilityScoped()
    {
        // The guard that made this task necessary: FacilityScopeBehavior is opt-in by marker interface,
        // and a list that forgets the marker shows the whole estate to a facility-bound user. Every
        // List*Query over a warehouse-bearing document must opt in; the exempt ones are master data.
        var exempt = new HashSet<string>
        {
            "ListItemsQuery", "ListItemCategoriesQuery", "ListItemTagsQuery", "ListItemUnitConversionsQuery",
            "ListItemBarcodesQuery", "ListLabelTemplatesQuery", "ListItemClassificationsQuery", "ListManufacturersQuery",
            "ListSuppliersQuery", "ListSupplierItemsQuery", "ListSupplierContractsQuery", "ListPriceVariancesQuery",
            "ListUnitsOfMeasureQuery", "ListWarehousesQuery", "ListWarehouseLocationsQuery", "ListPickingStrategyPoliciesQuery",
            "ListProcedureTemplatesQuery", "ListLogicalKitsQuery", "ListRfqsQuery", "ListRfqQuotationsQuery",
            "ListProductRecallsQuery", "ListConsignmentAgreementsQuery", "ListConsignmentConsumptionsQuery",
            "ListTemperatureReadingsQuery", "ListTemperatureExcursionsQuery", "ListQuarantinedStockQuery",
            "ListInventoryAdjustmentsQuery", "ListDisposalRequestsQuery", "ListReturnsQuery", "ListSupplierReturnsQuery",
            "ListPickListsQuery", "ListRfidTagsQuery", "ListRfidReadsQuery",
        };

        var offenders = typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory.", StringComparison.Ordinal) == true)
            .Where(t => t.Name.StartsWith("List", StringComparison.Ordinal) && t.Name.EndsWith("Query", StringComparison.Ordinal))
            .Where(t => !exempt.Contains(t.Name))
            .Where(t => !typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(offenders.Count == 0, "Inventory list queries not facility-scoped: " + string.Join(", ", offenders));
    }

    public void Dispose() => _fixture.Dispose();
}
