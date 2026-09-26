using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.ColdChain;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Features.Inventory.Quarantine;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Application.Features.Inventory.SupplierReturns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// One representative per area left out of the first scoping pass: a document in the alpha
/// facility and one in beta, and a caller bound to alpha sees only alpha's. Recalls are the
/// exception on purpose -- a safety notice is estate-wide -- and the test says so.
/// </summary>
public class InventoryListFacilityScopePass2Tests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _alphaStoreId;
    private readonly Guid _betaStoreId;
    private readonly Guid _itemId;
    private readonly Guid _uomId;
    private readonly Guid _supplierId;

    private static string Number(string prefix, Guid id) => $"{prefix}-{id.ToString()[^6..]}";

    public InventoryListFacilityScopePass2Tests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM-1", "Item", category.Id, uom.Id);
        var supplier = Supplier.Create("SUP1", "Supplier One");
        var alphaStore = Warehouse.Create("WH-A", "Alpha store", facilityId: _alpha);
        var betaStore = Warehouse.Create("WH-B", "Beta store", facilityId: _beta);

        _fixture.DbContext.AddRange(category, uom, item, supplier, alphaStore, betaStore);
        _fixture.DbContext.SaveChanges();

        _alphaStoreId = alphaStore.Id;
        _betaStoreId = betaStore.Id;
        _itemId = item.Id;
        _uomId = uom.Id;
        _supplierId = supplier.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Through the behaviour, as alpha's caller: the pipeline is where the facility is forced onto the request.</summary>
    private async Task<TResponse> AsAlphaAsync<TQuery, TResponse>(TQuery query, IRequestHandler<TQuery, TResponse> handler)
        where TQuery : IRequest<TResponse>, IFacilityScopedReportQuery
        where TResponse : Result
    {
        _scope.RestrictedFacilityId = _alpha;
        var behavior = new FacilityScopeBehavior<TQuery, TResponse>(_scope);
        return await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);
    }

    private void Save(params object[] entities)
    {
        _fixture.DbContext.AddRange(entities);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task PickLists_AreScopedByTheSupplyingWarehouse()
    {
        // A store cannot requisition from itself, so each requisition crosses sites; what scopes the pick
        // list is the warehouse doing the picking.
        var alphaReq = DepartmentRequisition.Create(id => Number("DR", id), _betaStoreId, _alphaStoreId);
        var betaReq = DepartmentRequisition.Create(id => Number("DR", id), _alphaStoreId, _betaStoreId);
        Save(alphaReq, betaReq);
        Save(PickList.Create(id => Number("PL", id), alphaReq.Id, _alphaStoreId), PickList.Create(id => Number("PL", id), betaReq.Id, _betaStoreId));

        var result = await AsAlphaAsync(new ListPickListsQuery(), new ListPickListsQueryHandler(_fixture.DbContext));

        Assert.Equal("Alpha store", Assert.Single(result.Value).SupplyingWarehouseName);
    }

    [Fact]
    public async Task InventoryAdjustments_AreScopedByWarehouse()
    {
        Save(InventoryAdjustment.Create(id => Number("ADJ", id), _alphaStoreId, null, null),
             InventoryAdjustment.Create(id => Number("ADJ", id), _betaStoreId, null, null));

        var result = await AsAlphaAsync(new ListInventoryAdjustmentsQuery(), new ListInventoryAdjustmentsQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value).WarehouseId);
    }

    [Fact]
    public async Task Returns_AreScopedByWarehouse()
    {
        var now = DateTimeOffset.UtcNow;
        Save(ReturnTransaction.Create(id => Number("RT", id), ReturnType.DepartmentToWarehouse, _itemId, 1m, _uomId, _alphaStoreId, now, "unused"),
             ReturnTransaction.Create(id => Number("RT", id), ReturnType.DepartmentToWarehouse, _itemId, 1m, _uomId, _betaStoreId, now, "unused"));

        var result = await AsAlphaAsync(new ListReturnsQuery(), new ListReturnsQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value.Items).WarehouseId);
    }

    [Fact]
    public async Task SupplierReturns_AreScopedByWarehouse()
    {
        Save(SupplierReturn.Create(id => Number("SR", id), _supplierId, _alphaStoreId, SupplierReturnReason.QualityRejection),
             SupplierReturn.Create(id => Number("SR", id), _supplierId, _betaStoreId, SupplierReturnReason.QualityRejection));

        var result = await AsAlphaAsync(new ListSupplierReturnsQuery(null, null), new ListSupplierReturnsQueryHandler(_fixture.DbContext));

        Assert.Equal("Alpha store", Assert.Single(result.Value.Items).WarehouseName);
    }

    [Fact]
    public async Task Disposals_AreScopedByWarehouse()
    {
        var now = DateTimeOffset.UtcNow;
        Save(DisposalRequest.Create(id => Number("DSP", id), _itemId, 1m, _uomId, _alphaStoreId, DisposalReason.Expired, DisposalMethod.GeneralWaste, "expired", now),
             DisposalRequest.Create(id => Number("DSP", id), _itemId, 1m, _uomId, _betaStoreId, DisposalReason.Expired, DisposalMethod.GeneralWaste, "expired", now));

        var result = await AsAlphaAsync(new ListDisposalRequestsQuery(), new ListDisposalRequestsQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value.Items).WarehouseId);
    }

    [Fact]
    public async Task QuarantinedStock_IsScopedByWarehouse()
    {
        Save(StockBalance.Create(_itemId, _alphaStoreId, null, null, StockStatus.Quarantine, 3m),
             StockBalance.Create(_itemId, _betaStoreId, null, null, StockStatus.Quarantine, 4m));

        var result = await AsAlphaAsync(new ListQuarantinedStockQuery(), new ListQuarantinedStockQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value).WarehouseId);
    }

    [Fact]
    public async Task ConsignmentAgreements_AreScopedByWarehouse()
    {
        var from = new DateOnly(2026, 1, 1);
        Save(ConsignmentAgreement.Create(id => Number("CA", id), _supplierId, _alphaStoreId, ConsignmentModel.Consignment, from),
             ConsignmentAgreement.Create(id => Number("CA", id), _supplierId, _betaStoreId, ConsignmentModel.Consignment, from));

        var result = await AsAlphaAsync(new ListConsignmentAgreementsQuery(), new ListConsignmentAgreementsQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value.Items).WarehouseId);
    }

    [Fact]
    public async Task TemperatureReadings_AreScopedByWarehouse()
    {
        var at = DateTimeOffset.UtcNow;
        Save(TemperatureReading.Create(_alphaStoreId, 4m, at), TemperatureReading.Create(_betaStoreId, 4m, at));

        var result = await AsAlphaAsync(new ListTemperatureReadingsQuery(), new ListTemperatureReadingsQueryHandler(_fixture.DbContext));

        Assert.Equal(_alphaStoreId, Assert.Single(result.Value).WarehouseId);
    }

    [Fact]
    public async Task ProductRecalls_AreDeliberatelyEstateWide()
    {
        // A recall is a safety notice. Hiding it from a site would be the opposite of the point, so
        // the list is facility-agnostic and a facility-bound caller sees every recall.
        Assert.True(typeof(IFacilityAgnosticQuery).IsAssignableFrom(typeof(ListProductRecallsQuery)));

        var at = DateTimeOffset.UtcNow;
        Save(ProductRecall.Create(id => Number("RC", id), _itemId, RecallSource.Manufacturer, RecallClassification.ClassI, "defect", at));

        _scope.RestrictedFacilityId = _alpha;
        var result = await new ListProductRecallsQueryHandler(_fixture.DbContext).Handle(new ListProductRecallsQuery(), CancellationToken.None);

        Assert.Single(result.Value.Items);
    }

    public void Dispose() => _fixture.Dispose();
}
