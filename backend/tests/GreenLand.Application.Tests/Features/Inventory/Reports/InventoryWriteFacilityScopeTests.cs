using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// Facility isolation for the inventory writes (HIS-042). The reads hide another site's warehouses
/// and documents; these prove a facility-bound caller cannot act on them anyway by naming an id --
/// and that every write which names a warehouse or a document says so with a marker, so a new one
/// cannot forget.
/// </summary>
public class InventoryWriteFacilityScopeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _alphaStoreId;
    private readonly Guid _betaStoreId;
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _betaOrderId;

    public InventoryWriteFacilityScopeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM-1", "Item", category.Id, uom.Id);
        var supplier = Supplier.Create("SUP1", "Supplier One");
        var alphaStore = Warehouse.Create("WH-A", "Alpha store", facilityId: _alpha);
        var betaStore = Warehouse.Create("WH-B", "Beta store", facilityId: _beta);

        var betaOrder = PurchaseOrder.Create("PO-BETA-1", supplier.Id, betaStore.Id);
        betaOrder.AddLine(item.Id, 5m);
        betaOrder.Submit();

        _fixture.DbContext.AddRange(category, uom, item, supplier, alphaStore, betaStore, betaOrder);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _alphaStoreId = alphaStore.Id;
        _betaStoreId = betaStore.Id;
        _itemId = item.Id;
        _supplierId = supplier.Id;
        _betaOrderId = betaOrder.Id;
    }

    /// <summary>Through the behaviour with a handler that would succeed: what is measured is the refusal, not the write.</summary>
    private async Task<TResponse> ScopedAsync<TRequest, TResponse>(TRequest request, TResponse accepted)
        where TRequest : notnull
        where TResponse : Result
    {
        var behavior = new WarehouseScopeBehavior<TRequest, TResponse>(_scope, _fixture.DbContext);
        return await behavior.Handle(request, _ => Task.FromResult(accepted), CancellationToken.None);
    }

    private static readonly Result<Guid> Accepted = Result.Success(Guid.NewGuid());

    [Fact]
    public async Task PostingATransaction_ToAnotherFacilitysWarehouse_IsNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;

        var theirs = await ScopedAsync(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _betaStoreId, 1m, null, null, null), Accepted);
        var mine = await ScopedAsync(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _alphaStoreId, 1m, null, null, null), Accepted);

        Assert.True(theirs.IsFailure);
        Assert.Equal("Warehouse.NotFound", theirs.FirstError.Code);
        Assert.True(mine.IsSuccess);
    }

    [Fact]
    public async Task CreatingAPurchaseOrder_ForAnotherFacilitysWarehouse_IsNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;

        var theirs = await ScopedAsync(new CreatePurchaseOrderCommand(_supplierId, _betaStoreId, []), Accepted);

        Assert.True(theirs.IsFailure);
        Assert.Equal("Warehouse.NotFound", theirs.FirstError.Code);
    }

    [Fact]
    public async Task CreatingATransfer_TouchingAnotherFacilityOnEitherSide_IsNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;

        var outbound = await ScopedAsync(new CreateWarehouseTransferCommand(_alphaStoreId, _betaStoreId, null, []), Accepted);
        var inbound = await ScopedAsync(new CreateWarehouseTransferCommand(_betaStoreId, _alphaStoreId, null, []), Accepted);

        Assert.True(outbound.IsFailure);
        Assert.True(inbound.IsFailure);
    }

    [Fact]
    public async Task PostingAReceipt_AgainstAnotherFacilitysOrder_IsTheOrdersNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;

        var command = new CreateGoodsReceiptCommand(_betaOrderId, null, []);
        var theirs = await ScopedAsync(command, Accepted);

        Assert.True(theirs.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", theirs.FirstError.Code);

        _scope.RestrictedFacilityId = _beta;
        Assert.True((await ScopedAsync(command, Accepted)).IsSuccess);
    }

    [Fact]
    public async Task DrivingADocument_ApproveOrder_IsNotFoundOutsideTheFacility_AndUntouchedForAnUnrestrictedCaller()
    {
        _scope.RestrictedFacilityId = _alpha;
        var theirs = await ScopedAsync(new ApprovePurchaseOrderCommand(_betaOrderId), Result.Success());

        _scope.RestrictedFacilityId = null;
        var anyone = await ScopedAsync(new ApprovePurchaseOrderCommand(_betaOrderId), Result.Success());

        // An id nobody has: the handler answers, not the behaviour.
        _scope.RestrictedFacilityId = _alpha;
        var unknown = await ScopedAsync(new ApprovePurchaseOrderCommand(Guid.NewGuid()), Result.Success());

        Assert.True(theirs.IsFailure);
        Assert.Equal("PurchaseOrder.NotFound", theirs.FirstError.Code);
        Assert.True(anyone.IsSuccess);
        Assert.True(unknown.IsSuccess);
    }

    [Fact]
    public async Task CreatingACycleCount_ForAnotherFacilitysWarehouse_IsNotFound()
    {
        _scope.RestrictedFacilityId = _alpha;

        var theirs = await ScopedAsync(new CreateCycleCountCommand(_betaStoreId, DateOnly.FromDateTime(DateTime.UtcNow), null, null), Accepted);

        Assert.True(theirs.IsFailure);
        Assert.Equal("Warehouse.NotFound", theirs.FirstError.Code);
    }

    [Fact]
    public void EveryWarehouseOrDocumentBoundInventoryCommand_CarriesAScopeMarker()
    {
        // No exemption set. A command that names a warehouse (any *WarehouseId property) must say so
        // with IWarehouseScopedCommand; a command in a facility-scoped document family that names the
        // document (Id, or <Kind>Id for a kind the resolver knows) must say so with IDocumentScopedCommand.
        var inventoryTypes = typeof(FacilityScope).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsNested: false })
            .Where(t => t.Namespace?.Contains(".Features.Inventory", StringComparison.Ordinal) == true)
            .ToList();

        static string Feature(Type t)
        {
            var ns = t.Namespace!;
            var cut = Math.Max(ns.IndexOf(".Queries.", StringComparison.Ordinal), ns.IndexOf(".Commands.", StringComparison.Ordinal));
            return cut > 0 ? ns[..cut] : ns;
        }

        var scopedFeatures = inventoryTypes
            .Where(t => t.Name.StartsWith("List", StringComparison.Ordinal) && typeof(IInventoryFacilityScopedQuery).IsAssignableFrom(t))
            .Select(Feature)
            .ToHashSet();

        // <Kind>Id names a document of that kind; two older spellings are aliases.
        var kinds = Enum.GetNames<ScopedDocumentKind>().Select(k => k + "Id").Concat(["TransactionId", "AgreementId"]).ToHashSet();

        var commands = inventoryTypes
            .Where(t => t.Name.EndsWith("Command", StringComparison.Ordinal))
            .Where(t => t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();

        var unmarkedWarehouse = commands
            .Where(t => t.GetProperties().Any(p => p.Name.EndsWith("WarehouseId", StringComparison.Ordinal)))
            .Where(t => !typeof(IWarehouseScopedCommand).IsAssignableFrom(t))
            .Select(t => t.Name)
            .Order()
            .ToList();

        var unmarkedDocument = commands
            .Where(t => scopedFeatures.Contains(Feature(t)))
            .Where(t => t.GetProperties().Any(p => p.PropertyType == typeof(Guid) && !p.Name.EndsWith("WarehouseId", StringComparison.Ordinal) && (p.Name == "Id" || kinds.Contains(p.Name))))
            .Where(t => !typeof(IDocumentScopedCommand).IsAssignableFrom(t))
            .Select(t => t.Name)
            .Order()
            .ToList();

        Assert.True(unmarkedWarehouse.Count == 0 && unmarkedDocument.Count == 0,
            "Warehouse-naming inventory commands without IWarehouseScopedCommand: " + string.Join(", ", unmarkedWarehouse)
            + " | Document-bound inventory commands without IDocumentScopedCommand: " + string.Join(", ", unmarkedDocument));
        Assert.True(commands.Count >= 150, $"expected the full set of inventory commands to be scanned, found {commands.Count}");
    }

    public void Dispose() => _fixture.Dispose();
}
