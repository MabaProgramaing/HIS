using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// A write that names the warehouse(s) it touches outright. <c>WarehouseScopeBehavior</c> refuses it
/// for a facility-bound caller when any named warehouse lies outside their facility. A null entry
/// (an optional destination, an optional filter) names nothing and is skipped.
/// </summary>
public interface IWarehouseScopedCommand
{
    IEnumerable<Guid?> WarehouseIds { get; }
}

/// <summary>
/// A write that touches a document which belongs to a warehouse -- approve this order, void that
/// receipt, complete this count. The warehouse is looked up from the document, through the same
/// rule the HIS-026 get-by-id queries apply, so a facility-bound caller gets the ordinary NotFound
/// for a document outside their facility: the same answer an unknown id gets.
/// </summary>
public interface IDocumentScopedCommand
{
    Guid DocumentId { get; }

    ScopedDocumentKind DocumentKind { get; }
}

/// <summary>The document families a write can be bound to, each resolved to warehouse(s) or a facility.</summary>
public enum ScopedDocumentKind
{
    PurchaseOrder,
    GoodsReceipt,
    QualityInspection,
    AdvanceShippingNotice,
    CycleCount,
    InventoryAdjustment,
    DisposalRequest,
    ReturnTransaction,
    StockTransfer,
    WarehouseTransfer,
    DepartmentRequisition,
    PickList,
    StockReservation,
    SupplierReturn,
    InventoryTransaction,
    PatientConsumption,
    ConsignmentAgreement,
    ConsignmentConsumption,
    StockParLevel,
    KanbanBin,
    TemperatureExcursion,
    WarehouseLocation,
    Warehouse,
    RfidTag,
    /// <summary>A warehouse where it names one, a facility where it names one, group-wide otherwise.</summary>
    PickingStrategyPolicy,
    /// <summary>Carries its facility itself; a group-wide rule belongs to everyone.</summary>
    InventoryAlertRule,
    /// <summary>Carries its facility itself rather than a warehouse.</summary>
    PurchaseRequisition,
    /// <summary>Carries its facility itself rather than a warehouse.</summary>
    ReplenishmentSuggestion,
}

/// <summary>Where a document lives: the warehouses it names, or the facility it carries itself.</summary>
public sealed record DocumentPlacement(IReadOnlyList<Guid?> WarehouseIds, Guid? FacilityId)
{
    public static readonly DocumentPlacement Nowhere = new([], null);

    public static DocumentPlacement InWarehouses(params Guid?[] warehouseIds) => new(warehouseIds, null);

    public static DocumentPlacement InFacility(Guid? facilityId) => new([], facilityId);
}

/// <summary>
/// One place that says which warehouse (or facility) each document kind belongs to. Null means the
/// document does not exist -- the behaviour lets the handler answer that in its own words.
/// </summary>
public static class DocumentPlacementResolver
{
    public static async Task<DocumentPlacement?> ResolveAsync(
        IApplicationDbContext db, ScopedDocumentKind kind, Guid id, CancellationToken cancellationToken)
    {
        return kind switch
        {
            ScopedDocumentKind.PurchaseOrder => await One(db.PurchaseOrders.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.GoodsReceipt => await One(db.GoodsReceipts.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.QualityInspection => await One(
                db.QualityInspections.Where(x => x.Id == id)
                    .Select(x => db.GoodsReceipts.Where(g => g.Id == x.GoodsReceiptId).Select(g => (Guid?)g.WarehouseId).FirstOrDefault()),
                cancellationToken),
            ScopedDocumentKind.AdvanceShippingNotice => await One(db.AdvanceShippingNotices.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.CycleCount => await One(db.CycleCounts.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.InventoryAdjustment => await One(db.InventoryAdjustments.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.DisposalRequest => await One(db.DisposalRequests.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.ReturnTransaction => await One(db.ReturnTransactions.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.StockTransfer => await Two(db.StockTransfers.Where(x => x.Id == id).Select(x => new Pair(x.SourceWarehouseId, x.DestinationWarehouseId)), cancellationToken),
            ScopedDocumentKind.WarehouseTransfer => await Two(db.WarehouseTransfers.Where(x => x.Id == id).Select(x => new Pair(x.SourceWarehouseId, x.DestinationWarehouseId)), cancellationToken),
            ScopedDocumentKind.DepartmentRequisition => await Two(db.DepartmentRequisitions.Where(x => x.Id == id).Select(x => new Pair(x.RequestingWarehouseId, x.SupplyingWarehouseId)), cancellationToken),
            ScopedDocumentKind.PickList => await One(db.PickLists.Where(x => x.Id == id).Select(x => (Guid?)x.SupplyingWarehouseId), cancellationToken),
            ScopedDocumentKind.StockReservation => await One(db.StockReservations.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.SupplierReturn => await One(db.SupplierReturns.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.InventoryTransaction => await Two(db.InventoryTransactions.Where(x => x.Id == id).Select(x => new Pair(x.WarehouseId, x.DestinationWarehouseId)), cancellationToken),
            ScopedDocumentKind.PatientConsumption => await One(db.PatientConsumptions.Where(x => x.Id == id).Select(x => (Guid?)x.SourceWarehouseId), cancellationToken),
            ScopedDocumentKind.ConsignmentAgreement => await One(db.ConsignmentAgreements.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.ConsignmentConsumption => await One(db.ConsignmentConsumptions.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.StockParLevel => await One(db.StockParLevels.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.KanbanBin => await One(db.KanbanBins.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.TemperatureExcursion => await One(db.TemperatureExcursions.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.WarehouseLocation => await One(db.WarehouseLocations.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            ScopedDocumentKind.Warehouse => await One(db.Warehouses.Where(x => x.Id == id).Select(x => (Guid?)x.Id), cancellationToken),
            // A registered tag nobody has read yet has no site to be hidden from (HIS-025).
            ScopedDocumentKind.RfidTag => await db.RfidTags.Where(x => x.Id == id).Select(x => new { x.LastSeenWarehouseId }).FirstOrDefaultAsync(cancellationToken) is { } tag
                ? (tag.LastSeenWarehouseId is null ? DocumentPlacement.Nowhere : DocumentPlacement.InWarehouses(tag.LastSeenWarehouseId))
                : null,
            ScopedDocumentKind.PurchaseRequisition => await db.PurchaseRequisitions.Where(x => x.Id == id).Select(x => new { x.FacilityId }).FirstOrDefaultAsync(cancellationToken) is { } requisition
                ? DocumentPlacement.InFacility(requisition.FacilityId)
                : null,
            ScopedDocumentKind.PickingStrategyPolicy => await db.PickingStrategyPolicies.Where(x => x.Id == id).Select(x => new { x.WarehouseId, x.FacilityId }).FirstOrDefaultAsync(cancellationToken) is { } policy
                ? (policy.WarehouseId is { } warehouse ? DocumentPlacement.InWarehouses(warehouse) : policy.FacilityId is { } facility ? DocumentPlacement.InFacility(facility) : DocumentPlacement.Nowhere)
                : null,
            ScopedDocumentKind.InventoryAlertRule => await db.InventoryAlertRules.Where(x => x.Id == id).Select(x => new { x.FacilityId }).FirstOrDefaultAsync(cancellationToken) is { } rule
                ? (rule.FacilityId is { } ruleFacility ? DocumentPlacement.InFacility(ruleFacility) : DocumentPlacement.Nowhere)
                : null,
            ScopedDocumentKind.ReplenishmentSuggestion => await One(db.ReplenishmentSuggestions.Where(x => x.Id == id).Select(x => (Guid?)x.WarehouseId), cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No placement rule for this document kind."),
        };
    }

    private sealed record Pair(Guid First, Guid? Second);

    private static async Task<DocumentPlacement?> One(IQueryable<Guid?> warehouseId, CancellationToken cancellationToken)
    {
        var rows = await warehouseId.Take(1).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : DocumentPlacement.InWarehouses(rows[0]);
    }

    private static async Task<DocumentPlacement?> Two(IQueryable<Pair> pair, CancellationToken cancellationToken)
    {
        var rows = await pair.Take(1).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : DocumentPlacement.InWarehouses(rows[0].First, rows[0].Second);
    }
}
