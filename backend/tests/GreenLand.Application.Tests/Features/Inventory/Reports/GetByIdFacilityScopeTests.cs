using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Asns;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Application.Features.Inventory.CycleCounts.Queries.GetCycleCountById;
using GreenLand.Application.Features.Inventory.DepartmentRequisitions;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.GetGoodsReceiptById;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;
using GreenLand.Application.Features.Inventory.QualityInspections;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Application.Features.Inventory.StockTransfers;
using GreenLand.Application.Features.Inventory.SupplierReturns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// The nav hides another facility's documents; the URL must too. For every document family the
/// lists scope, opening beta's document as alpha's caller is NotFound -- the same answer as for an
/// id that does not exist, so a scoped caller cannot even learn that the document is there -- and
/// opening alpha's own still works.
/// </summary>
public class GetByIdFacilityScopeTests : IDisposable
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

    public GetByIdFacilityScopeTests()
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

    /// <summary>Alpha's document opens; beta's is NotFound -- both through the same handler and the same behaviour.</summary>
    private async Task AssertScopedAsync<TQuery, TResponse>(
        Func<Guid, TQuery> query, IRequestHandler<TQuery, TResponse> handler, Guid alphaId, Guid betaId)
        where TQuery : IRequest<TResponse>, IFacilityScopedReportQuery
        where TResponse : Result
    {
        var mine = await AsAlphaAsync(query(alphaId), handler);
        Assert.True(mine.IsSuccess, mine.IsFailure ? mine.FirstError.Code : string.Empty);

        var theirs = await AsAlphaAsync(query(betaId), handler);
        Assert.True(theirs.IsFailure);
        Assert.Equal(ErrorType.NotFound, theirs.FirstError.Type);
    }

    private (Guid AlphaId, Guid BetaId) PurchaseOrders()
    {
        var alpha = PurchaseOrder.Create(Number("PO-A", Guid.NewGuid()), _supplierId, _alphaStoreId);
        var beta = PurchaseOrder.Create(Number("PO-B", Guid.NewGuid()), _supplierId, _betaStoreId);
        alpha.AddLine(_itemId, 10m);
        beta.AddLine(_itemId, 10m);
        Save(alpha, beta);
        return (alpha.Id, beta.Id);
    }

    [Fact]
    public async Task PurchaseOrder_ById()
    {
        var (a, b) = PurchaseOrders();
        await AssertScopedAsync(id => new GetPurchaseOrderByIdQuery(id), new GetPurchaseOrderByIdQueryHandler(_fixture.DbContext), a, b);
    }

    [Fact]
    public async Task GoodsReceipt_ById()
    {
        var (poA, poB) = PurchaseOrders();
        var at = DateTimeOffset.UtcNow;
        var alpha = GoodsReceipt.Create(id => Number("GRN", id), poA, _alphaStoreId, at);
        var beta = GoodsReceipt.Create(id => Number("GRN", id), poB, _betaStoreId, at);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetGoodsReceiptByIdQuery(id), new GetGoodsReceiptByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task QualityInspection_ById_FollowsItsReceipt()
    {
        var (poA, poB) = PurchaseOrders();
        var at = DateTimeOffset.UtcNow;
        var receiptA = GoodsReceipt.Create(id => Number("GRN", id), poA, _alphaStoreId, at);
        var receiptB = GoodsReceipt.Create(id => Number("GRN", id), poB, _betaStoreId, at);
        Save(receiptA, receiptB);
        var alpha = QualityInspection.Create(id => Number("QI", id), receiptA.Id, Guid.NewGuid(), at, null);
        var beta = QualityInspection.Create(id => Number("QI", id), receiptB.Id, Guid.NewGuid(), at, null);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetQualityInspectionByIdQuery(id), new GetQualityInspectionByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task Asn_ById()
    {
        var (poA, poB) = PurchaseOrders();
        var due = new DateOnly(2026, 10, 1);
        var alpha = AdvanceShippingNotice.Create(id => Number("ASN", id), poA, _supplierId, _alphaStoreId, _alpha, due);
        var beta = AdvanceShippingNotice.Create(id => Number("ASN", id), poB, _supplierId, _betaStoreId, _beta, due);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetAsnQuery(id), new GetAsnQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task CycleCount_ById()
    {
        var alpha = CycleCount.Create(id => Number("CC", id), _alphaStoreId, new DateOnly(2026, 9, 12));
        var beta = CycleCount.Create(id => Number("CC", id), _betaStoreId, new DateOnly(2026, 9, 12));
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetCycleCountByIdQuery(id), new GetCycleCountByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task StockTransfer_ById_IsVisibleToEitherEnd()
    {
        var gammaStore = Warehouse.Create("WH-C", "Gamma store", facilityId: Guid.NewGuid());
        Save(gammaStore);
        // Alpha -> beta touches alpha; beta -> gamma does not.
        var touching = StockTransfer.Create(id => Number("ST", id), _alphaStoreId, _betaStoreId);
        var elsewhere = StockTransfer.Create(id => Number("ST", id), _betaStoreId, gammaStore.Id);
        Save(touching, elsewhere);

        await AssertScopedAsync(id => new GetStockTransferByIdQuery(id), new GetStockTransferByIdQueryHandler(_fixture.DbContext), touching.Id, elsewhere.Id);
    }

    [Fact]
    public async Task DepartmentRequisition_ById_IsVisibleToEitherEnd()
    {
        var gammaStore = Warehouse.Create("WH-C", "Gamma store", facilityId: Guid.NewGuid());
        Save(gammaStore);
        var touching = DepartmentRequisition.Create(id => Number("DR", id), _alphaStoreId, _betaStoreId);
        var elsewhere = DepartmentRequisition.Create(id => Number("DR", id), _betaStoreId, gammaStore.Id);
        Save(touching, elsewhere);

        await AssertScopedAsync(id => new GetDepartmentRequisitionByIdQuery(id), new GetDepartmentRequisitionByIdQueryHandler(_fixture.DbContext), touching.Id, elsewhere.Id);
    }

    [Fact]
    public async Task PickList_ById()
    {
        var reqA = DepartmentRequisition.Create(id => Number("DR", id), _betaStoreId, _alphaStoreId);
        var reqB = DepartmentRequisition.Create(id => Number("DR", id), _alphaStoreId, _betaStoreId);
        Save(reqA, reqB);
        var alpha = PickList.Create(id => Number("PL", id), reqA.Id, _alphaStoreId);
        var beta = PickList.Create(id => Number("PL", id), reqB.Id, _betaStoreId);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetPickListByIdQuery(id), new GetPickListByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task InventoryAdjustment_ById()
    {
        var alpha = InventoryAdjustment.Create(id => Number("ADJ", id), _alphaStoreId, null, null);
        var beta = InventoryAdjustment.Create(id => Number("ADJ", id), _betaStoreId, null, null);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetInventoryAdjustmentByIdQuery(id), new GetInventoryAdjustmentByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task Return_ById()
    {
        var now = DateTimeOffset.UtcNow;
        var alpha = ReturnTransaction.Create(id => Number("RT", id), ReturnType.DepartmentToWarehouse, _itemId, 1m, _uomId, _alphaStoreId, now, "unused");
        var beta = ReturnTransaction.Create(id => Number("RT", id), ReturnType.DepartmentToWarehouse, _itemId, 1m, _uomId, _betaStoreId, now, "unused");
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetReturnByIdQuery(id), new GetReturnByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task SupplierReturn_ById()
    {
        var alpha = SupplierReturn.Create(id => Number("SR", id), _supplierId, _alphaStoreId, SupplierReturnReason.QualityRejection);
        var beta = SupplierReturn.Create(id => Number("SR", id), _supplierId, _betaStoreId, SupplierReturnReason.QualityRejection);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetSupplierReturnByIdQuery(id), new GetSupplierReturnByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task Disposal_ById()
    {
        var now = DateTimeOffset.UtcNow;
        var alpha = DisposalRequest.Create(id => Number("DSP", id), _itemId, 1m, _uomId, _alphaStoreId, DisposalReason.Expired, DisposalMethod.GeneralWaste, "expired", now);
        var beta = DisposalRequest.Create(id => Number("DSP", id), _itemId, 1m, _uomId, _betaStoreId, DisposalReason.Expired, DisposalMethod.GeneralWaste, "expired", now);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetDisposalRequestByIdQuery(id), new GetDisposalRequestByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public async Task ConsignmentAgreement_ById()
    {
        var from = new DateOnly(2026, 1, 1);
        var alpha = ConsignmentAgreement.Create(id => Number("CA", id), _supplierId, _alphaStoreId, ConsignmentModel.Consignment, from);
        var beta = ConsignmentAgreement.Create(id => Number("CA", id), _supplierId, _betaStoreId, ConsignmentModel.Consignment, from);
        Save(alpha, beta);

        await AssertScopedAsync(id => new GetConsignmentAgreementByIdQuery(id), new GetConsignmentAgreementByIdQueryHandler(_fixture.DbContext), alpha.Id, beta.Id);
    }

    [Fact]
    public void EveryGetByIdOfAScopedDocument_IsFacilityScoped()
    {
        // The lists decide which document families are facility-bound; a get-by-id in the same feature
        // must follow, or the URL becomes the way around the nav.
        var inventoryTypes = typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory.", StringComparison.Ordinal) == true)
            .ToList();

        static string Feature(Type t)
        {
            var ns = t.Namespace!;
            var queries = ns.IndexOf(".Queries.", StringComparison.Ordinal);
            return queries > 0 ? ns[..queries] : ns;
        }

        var scopedFeatures = inventoryTypes
            .Where(t => t.Name.StartsWith("List", StringComparison.Ordinal) && typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t))
            .Select(Feature)
            .ToHashSet();

        var offenders = inventoryTypes
            .Where(t => t.Name.StartsWith("Get", StringComparison.Ordinal) && t.Name.EndsWith("Query", StringComparison.Ordinal))
            .Where(t => t.GetProperty("Id")?.PropertyType == typeof(Guid))
            .Where(t => scopedFeatures.Contains(Feature(t)))
            .Where(t => !typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(offenders.Count == 0, "Get-by-id queries of facility-scoped documents that are not themselves scoped: " + string.Join(", ", offenders));
    }

    public void Dispose() => _fixture.Dispose();
}
