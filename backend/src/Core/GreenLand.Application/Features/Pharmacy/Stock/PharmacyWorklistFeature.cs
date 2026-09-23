using FluentValidation;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Common.Events;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Stock;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PharmacyWorklistItemDto(
    Guid Id,
    PharmacyStockWorklistKind Kind,
    Guid PharmacyLocationId,
    string LocationCode,
    string LocationNameEn,
    string? LocationNameAr,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    string? BrandNameAr,
    Guid MedicationConceptId,
    string MedicationCode,
    string MedicationGenericName,
    string? MedicationGenericNameAr,
    Guid InventoryItemId,
    string StockUnitName,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    int? DaysToExpiry,
    decimal AvailableQuantity,
    decimal? ThresholdQuantity,
    int OpenDemandCount,
    decimal OpenDemandQuantity,
    DateTimeOffset DetectedAt,
    DateTimeOffset LastEvaluatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record PharmacyWorklistCountsDto(int LowStock, int NearExpiry, int StockOut);

// ---- Queries ---------------------------------------------------------------------------------

/// <summary>
/// One of the three stock worklists (spec §9; HIS-072), read from the projection the Inventory
/// events maintain -- never computed off the ledger on the way in. Facility-scoped like every
/// pharmacy list; a location narrows it further.
/// </summary>
public sealed record PharmacyWorklistsQuery(
    PharmacyStockWorklistKind Kind,
    Guid? PharmacyLocationId = null,
    bool IncludeResolved = false,
    int Limit = 200) : IQuery<Result<IReadOnlyList<PharmacyWorklistItemDto>>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:stock:read";

    public Guid? FacilityId { get; set; }
}

public sealed class PharmacyWorklistsQueryValidator : AbstractValidator<PharmacyWorklistsQuery>
{
    public PharmacyWorklistsQueryValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Limit).InclusiveBetween(1, 1000);
    }
}

public sealed class PharmacyWorklistsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<PharmacyWorklistsQuery, Result<IReadOnlyList<PharmacyWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyWorklistItemDto>>> Handle(
        PharmacyWorklistsQuery request, CancellationToken cancellationToken)
    {
        var items = dbContext.PharmacyStockWorklistItems.AsNoTracking().Where(w => w.Kind == request.Kind);

        if (!request.IncludeResolved)
            items = items.Where(w => w.ResolvedAt == null);

        if (request.PharmacyLocationId is { } locationId)
            items = items.Where(w => w.PharmacyLocationId == locationId);

        if (request.FacilityId is { } facilityId)
            items = items.Where(w => dbContext.Warehouses.Any(x => x.Id == w.WarehouseId && x.FacilityId == facilityId));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // Ordered and cut in SQL (HIS-129, closing HIS-072's follow-up (b)). Three of the four sort
        // keys translate on every provider; the fourth, DetectedAt, is a DateTimeOffset, which SQLite
        // cannot ORDER BY -- so the SQL order ends on Id instead. Id is unique, which makes the order
        // TOTAL and the cut repeatable. The old code was not merely slower: it fed an unordered result
        // set into a stable in-memory sort, so which rows survived a tie at the limit boundary varied
        // between runs. This is more deterministic than what it replaces, not less.
        var ordered = items
            .OrderByDescending(w => w.ResolvedAt == null)
            .ThenBy(w => w.ExpiryDate == null)
            .ThenBy(w => w.ExpiryDate)
            .ThenBy(w => w.AvailableQuantity)
            .ThenBy(w => w.Id)
            .Take(request.Limit);

        var rows = await (
            from w in ordered
            join location in dbContext.PharmacyLocations.AsNoTracking() on w.PharmacyLocationId equals location.Id
            join product in dbContext.MedicationProducts.AsNoTracking() on w.MedicationProductId equals product.Id
            join concept in dbContext.MedicationConcepts.AsNoTracking() on w.MedicationConceptId equals concept.Id
            join item in dbContext.Items.AsNoTracking() on w.InventoryItemId equals item.Id
            join stockUnit in dbContext.UnitsOfMeasure.AsNoTracking() on item.BaseUomId equals stockUnit.Id
            select new
            {
                w.Id, w.Kind, w.PharmacyLocationId, location.Code, location.NameEn, location.NameAr,
                w.MedicationProductId, ProductCode = product.Code, product.BrandNameEn, product.BrandNameAr,
                w.MedicationConceptId, MedicationCode = concept.Code, concept.GenericNameEn, concept.GenericNameAr,
                w.InventoryItemId, StockUnitName = stockUnit.Name,
                w.StockLotId, w.LotNumber, w.ExpiryDate, w.AvailableQuantity, w.ThresholdQuantity,
                w.OpenDemandCount, w.OpenDemandQuantity, w.DetectedAt, w.LastEvaluatedAt, w.ResolvedAt,
            })
            .ToListAsync(cancellationToken);

        // The page is re-sorted here purely to put DetectedAt back as the last tiebreak, which SQL
        // could not do. This sorts at most Limit rows, never the whole worklist, and cannot change
        // which rows are in the page -- only their order within it.
        var result = rows
            .OrderByDescending(r => r.ResolvedAt == null)
            .ThenBy(r => r.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(r => r.AvailableQuantity)
            .ThenBy(r => r.DetectedAt)
            .Select(r => new PharmacyWorklistItemDto(
                r.Id, r.Kind, r.PharmacyLocationId, r.Code, r.NameEn, r.NameAr,
                r.MedicationProductId, r.ProductCode, r.BrandNameEn, r.BrandNameAr,
                r.MedicationConceptId, r.MedicationCode, r.GenericNameEn, r.GenericNameAr,
                r.InventoryItemId, r.StockUnitName,
                r.StockLotId == Guid.Empty ? null : r.StockLotId, r.LotNumber, r.ExpiryDate,
                r.ExpiryDate is { } expiry ? expiry.DayNumber - today.DayNumber : null,
                r.AvailableQuantity, r.ThresholdQuantity, r.OpenDemandCount, r.OpenDemandQuantity,
                r.DetectedAt, r.LastEvaluatedAt, r.ResolvedAt))
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyWorklistItemDto>>(result);
    }
}

/// <summary>Open-line counts for the three tiles on the dashboard and the nav badges.</summary>
public sealed record PharmacyWorklistCountsQuery(Guid? PharmacyLocationId = null)
    : IQuery<Result<PharmacyWorklistCountsDto>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:stock:read";

    public Guid? FacilityId { get; set; }
}

public sealed class PharmacyWorklistCountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyWorklistCountsQuery, Result<PharmacyWorklistCountsDto>>
{
    public async Task<Result<PharmacyWorklistCountsDto>> Handle(PharmacyWorklistCountsQuery request, CancellationToken cancellationToken)
    {
        var open = dbContext.PharmacyStockWorklistItems.AsNoTracking().Where(w => w.ResolvedAt == null);

        if (request.PharmacyLocationId is { } locationId)
            open = open.Where(w => w.PharmacyLocationId == locationId);

        if (request.FacilityId is { } facilityId)
            open = open.Where(w => dbContext.Warehouses.Any(x => x.Id == w.WarehouseId && x.FacilityId == facilityId));

        var counts = await open
            .GroupBy(w => w.Kind)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int Of(PharmacyStockWorklistKind kind) => counts.FirstOrDefault(c => c.Kind == kind)?.Count ?? 0;

        return Result.Success(new PharmacyWorklistCountsDto(
            Of(PharmacyStockWorklistKind.LowStock), Of(PharmacyStockWorklistKind.NearExpiry), Of(PharmacyStockWorklistKind.StockOut)));
    }
}

// ---- Evaluation ------------------------------------------------------------------------------

/// <summary>
/// Re-derives the worklist lines for one item at one warehouse from Inventory's read models and
/// the pharmacy's open orders. Called by the event projector, never by a page: the ledger is read
/// when it changes, not when somebody looks.
/// </summary>
public interface IPharmacyStockWorklistEvaluator
{
    Task EvaluateAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);
}

public sealed class PharmacyStockWorklistEvaluator(
    IApplicationDbContext dbContext,
    IDateTimeProvider clock,
    IOptions<PharmacyOptions> options) : IPharmacyStockWorklistEvaluator
{
    public async Task EvaluateAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken)
    {
        if (warehouseIds.Count == 0)
            return;

        // Only pharmacy warehouses and only medication items can be on a pharmacy worklist.
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.IsActive && warehouseIds.Contains(l.WarehouseId))
            .Select(l => new { l.Id, l.WarehouseId })
            .ToListAsync(cancellationToken);

        if (locations.Count == 0)
            return;

        var pharmacyWarehouseIds = locations.Select(l => l.WarehouseId).Distinct().ToList();

        var productQuery = dbContext.MedicationProducts.AsNoTracking().Where(p => p.IsActive);

        if (itemIds.Count > 0)
            productQuery = productQuery.Where(p => itemIds.Contains(p.InventoryItemId));
        else
            productQuery = productQuery.Where(p => dbContext.StockBalances.Any(b => b.ItemId == p.InventoryItemId && pharmacyWarehouseIds.Contains(b.WarehouseId)));

        var products = await productQuery
            .Select(p => new { p.Id, p.InventoryItemId, p.MedicationConceptId })
            .ToListAsync(cancellationToken);

        if (products.Count == 0)
            return;

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var nearExpiryCutoff = today.AddDays(options.Value.NearExpiryWorklistDays);
        var productItemIds = products.Select(p => p.InventoryItemId).Distinct().ToList();

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => productItemIds.Contains(b.ItemId) && pharmacyWarehouseIds.Contains(b.WarehouseId)
                        && b.StockStatus == StockStatus.Available && b.QuantityOnHand > 0)
            .Select(b => new { b.ItemId, b.WarehouseId, b.StockLotId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var lotIds = balances.Where(b => b.StockLotId != null).Select(b => b.StockLotId!.Value).Distinct().ToList();
        var lots = lotIds.Count == 0
            ? []
            : await dbContext.StockLots.AsNoTracking()
                .Where(l => lotIds.Contains(l.Id))
                .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate, l.IsRecallBlocked })
                .ToListAsync(cancellationToken);
        var lotById = lots.ToDictionary(l => l.Id);

        var parLevels = await dbContext.StockParLevels.AsNoTracking()
            .Where(p => p.IsActive && productItemIds.Contains(p.ItemId) && pharmacyWarehouseIds.Contains(p.WarehouseId))
            .Select(p => new { p.ItemId, p.WarehouseId, p.LocationId, p.ReorderPoint })
            .ToListAsync(cancellationToken);

        var conceptIds = products.Select(p => p.MedicationConceptId).Distinct().ToList();
        var locationIds = locations.Select(l => l.Id).ToList();

        var openDemand = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.PharmacyLocationId != null && locationIds.Contains(o.PharmacyLocationId.Value)
                        && o.MedicationConceptId != null && conceptIds.Contains(o.MedicationConceptId.Value)
                        && o.Status != PharmacyOrderStatus.Dispensed && o.Status != PharmacyOrderStatus.Cancelled
                        && o.Status != PharmacyOrderStatus.Rejected)
            .GroupBy(o => new { o.PharmacyLocationId, o.MedicationConceptId })
            .Select(g => new
            {
                LocationId = g.Key.PharmacyLocationId!.Value,
                ConceptId = g.Key.MedicationConceptId!.Value,
                Count = g.Count(),
                Quantity = g.Sum(o => (o.RequestedQuantity ?? 0m) - o.DispensedQuantity),
            })
            .ToListAsync(cancellationToken);

        var existing = await dbContext.PharmacyStockWorklistItems
            .Where(w => locationIds.Contains(w.PharmacyLocationId) && productItemIds.Contains(w.InventoryItemId))
            .ToListAsync(cancellationToken);

        foreach (var location in locations)
        {
            foreach (var product in products)
            {
                var itemBalances = balances.Where(b => b.ItemId == product.InventoryItemId && b.WarehouseId == location.WarehouseId).ToList();

                bool Usable(Guid? lotId) =>
                    lotId is null || (lotById.TryGetValue(lotId.Value, out var lot) && !lot.IsRecallBlocked && (lot.ExpiryDate is null || lot.ExpiryDate >= today));

                var available = itemBalances.Where(b => Usable(b.StockLotId)).Sum(b => b.QuantityOnHand);

                var reorderPoint = parLevels
                    .Where(p => p.ItemId == product.InventoryItemId && p.WarehouseId == location.WarehouseId)
                    .OrderByDescending(p => p.LocationId != null)
                    .Select(p => (decimal?)p.ReorderPoint)
                    .FirstOrDefault();

                var demand = openDemand.FirstOrDefault(d => d.LocationId == location.Id && d.ConceptId == product.MedicationConceptId);
                var demandCount = demand?.Count ?? 0;
                var demandQuantity = Math.Max(0m, demand?.Quantity ?? 0m);

                // Low stock: at or below the reorder point but not out. Stock-out: nothing usable and
                // somebody is waiting for it. Both are measured in the item's stock unit.
                Reconcile(
                    existing, location.Id, location.WarehouseId, product.Id, product.InventoryItemId, product.MedicationConceptId,
                    PharmacyStockWorklistKind.LowStock, Guid.Empty, null, null,
                    isOpen: reorderPoint is { } rp && available > 0 && available <= rp,
                    available, reorderPoint, 0, 0m, now);

                Reconcile(
                    existing, location.Id, location.WarehouseId, product.Id, product.InventoryItemId, product.MedicationConceptId,
                    PharmacyStockWorklistKind.StockOut, Guid.Empty, null, null,
                    isOpen: available <= 0 && demandCount > 0,
                    available, reorderPoint, demandCount, demandQuantity, now);

                // Near expiry: one line per usable lot inside the window; lots that left the window,
                // ran out or expired outright resolve their line.
                var lotQuantities = itemBalances
                    .Where(b => b.StockLotId != null && Usable(b.StockLotId))
                    .GroupBy(b => b.StockLotId!.Value)
                    .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

                var nearExpiryLotIds = lotQuantities.Keys
                    .Where(id => lotById.TryGetValue(id, out var lot) && lot.ExpiryDate is { } expiry && expiry <= nearExpiryCutoff)
                    .ToHashSet();

                foreach (var lotId in nearExpiryLotIds)
                {
                    var lot = lotById[lotId];
                    Reconcile(
                        existing, location.Id, location.WarehouseId, product.Id, product.InventoryItemId, product.MedicationConceptId,
                        PharmacyStockWorklistKind.NearExpiry, lotId, lot.LotNumber, lot.ExpiryDate,
                        isOpen: true, lotQuantities[lotId], null, 0, 0m, now);
                }

                foreach (var stale in existing.Where(w =>
                             w.PharmacyLocationId == location.Id && w.InventoryItemId == product.InventoryItemId
                             && w.Kind == PharmacyStockWorklistKind.NearExpiry && w.IsOpen && !nearExpiryLotIds.Contains(w.StockLotId)))
                {
                    stale.Resolve(now);
                }
            }
        }
    }

    private void Reconcile(
        List<PharmacyStockWorklistItem> existing,
        Guid locationId, Guid warehouseId, Guid productId, Guid itemId, Guid conceptId,
        PharmacyStockWorklistKind kind, Guid lotId, string? lotNumber, DateOnly? expiryDate,
        bool isOpen, decimal available, decimal? threshold, int demandCount, decimal demandQuantity, DateTimeOffset now)
    {
        var line = existing.FirstOrDefault(w =>
            w.PharmacyLocationId == locationId && w.InventoryItemId == itemId && w.Kind == kind && w.StockLotId == lotId);

        if (!isOpen)
        {
            line?.Resolve(now);
            return;
        }

        if (line is null)
        {
            line = PharmacyStockWorklistItem.Open(
                locationId, warehouseId, itemId, productId, conceptId, kind, now,
                lotId == Guid.Empty ? null : lotId, lotNumber, expiryDate);
            dbContext.PharmacyStockWorklistItems.Add(line);
            existing.Add(line);
        }

        line.Evaluate(available, threshold, demandCount, demandQuantity, now, lotNumber, expiryDate);
    }
}

// ---- Projector -------------------------------------------------------------------------------

/// <summary>
/// The Inventory-event subscription that keeps the worklists and the availability cache current
/// (spec §9 "backed by Inventory events (no polling of the ledger)"). Every stock event names the
/// item and/or warehouse it touched; the projector re-evaluates exactly those and invalidates the
/// panel cache. Re-evaluation is idempotent -- it recomputes state rather than applying a delta --
/// so a redelivered outbox message needs no inbox guard. Pharmacy orders themselves (the "open
/// demand" half of a stock-out) are re-checked on the next stock event for the item; a stock-out
/// with no demand yet is not a worklist line until an order arrives and stock moves.
/// </summary>
public sealed class PharmacyStockWorklistProjector(
    IPharmacyStockWorklistEvaluator evaluator,
    IPharmacyAvailabilityCache cache,
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ILogger<PharmacyStockWorklistProjector> logger) : INotificationHandler<IntegrationEventNotification>
{
    /// <summary>The events after which a pharmacy figure can have changed.</summary>
    public static readonly IReadOnlySet<string> StockEvents = new HashSet<string>(StringComparer.Ordinal)
    {
        InventoryEventTypes.StockIssued,
        InventoryEventTypes.StockReturned,
        InventoryEventTypes.StockTransferred,
        InventoryEventTypes.StockStatusChanged,
        InventoryEventTypes.StockQuarantined,
        InventoryEventTypes.QuarantineReleased,
        InventoryEventTypes.StockReserved,
        InventoryEventTypes.ReservationReleased,
        InventoryEventTypes.GoodsReceived,
        InventoryEventTypes.PartialReceiptRecorded,
        InventoryEventTypes.InventoryAdjusted,
        InventoryEventTypes.StockLowDetected,
        InventoryEventTypes.StockOutDetected,
        InventoryEventTypes.ItemExpiringSoon,
        InventoryEventTypes.ItemExpired,
        InventoryEventTypes.StockDisposed,
        InventoryEventTypes.CycleCountCompleted,
        InventoryEventTypes.StockIssuedToDepartment,
        InventoryEventTypes.ProductRecallActivated,
        InventoryEventTypes.ProductRecallClosed,
    };

    private static readonly string[] ItemKeys = ["itemId"];

    private static readonly string[] WarehouseKeys = ["warehouseId", "sourceWarehouseId", "destinationWarehouseId"];

    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var message = notification.Event;

        if (!StockEvents.Contains(message.EventType))
            return;

        cache.Invalidate();

        var itemIds = Read(message.Payload, ItemKeys);
        var warehouseIds = Read(message.Payload, WarehouseKeys);

        // An event that names a lot but not its warehouse (expiry, recall) is resolved through the
        // balances the lot sits in; one that names neither cannot be placed and is left alone.
        if (warehouseIds.Count == 0 && message.Payload.TryGetValue("stockLotId", out var lotText) && Guid.TryParse(lotText, out var lotId))
        {
            var placements = await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.StockLotId == lotId)
                .Select(b => new { b.ItemId, b.WarehouseId })
                .Distinct()
                .ToListAsync(cancellationToken);

            itemIds = placements.Select(p => p.ItemId).Distinct().ToList();
            warehouseIds = placements.Select(p => p.WarehouseId).Distinct().ToList();
        }

        if (warehouseIds.Count == 0)
        {
            logger.LogDebug("Inventory event {EventType} {EventId} names no warehouse; pharmacy worklists unchanged.", message.EventType, message.EventId);
            return;
        }

        await evaluator.EvaluateAsync(itemIds, warehouseIds, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static List<Guid> Read(IReadOnlyDictionary<string, string> payload, string[] keys)
    {
        var ids = new List<Guid>();

        foreach (var key in keys)
        {
            if (payload.TryGetValue(key, out var text) && Guid.TryParse(text, out var id) && id != Guid.Empty && !ids.Contains(id))
                ids.Add(id);
        }

        return ids;
    }
}

/// <summary>
/// The other half of a stock-out (spec §9; HIS-111).
///
/// <para>
/// <see cref="PharmacyStockWorklistProjector"/> keeps the worklists current from Inventory events,
/// and its own comment named what that leaves out: a worklist line needs demand <em>and</em> a stock
/// figure, so a stock-out only appeared when an order existed and stock moved. An order written
/// against an already-empty shelf moves nothing, so the shortage stayed invisible until the next
/// unrelated stock event for that item — which on a slow-moving medication could be days.
/// </para>
///
/// <para>
/// This subscribes to the order side. The same evaluator runs, over the item the order would be
/// filled from and the warehouse of the pharmacy it was sent to, so the entry appears when the
/// demand appears.
/// </para>
///
/// <para>
/// <b>No inbox guard, deliberately.</b> The evaluator recomputes a worklist entry's state rather
/// than applying a delta, so a redelivered event produces the same row — the same reasoning the
/// Inventory-side projector records for itself.
/// </para>
/// </summary>
public sealed class PharmacyOrderStockWorklistProjector(
    IPharmacyStockWorklistEvaluator evaluator,
    IPharmacyAvailabilityCache cache,
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ILogger<PharmacyOrderStockWorklistProjector> logger)
    : INotificationHandler<DomainEventNotification<PharmacyOrderQueuedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<PharmacyOrderQueuedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var queued = notification.DomainEvent;

        // An order with no medication cannot be short of anything in particular; it sits on the
        // unmapped worklist until somebody maps it, which is a different list.
        if (queued.MedicationConceptId is not { } conceptId)
            return;

        var warehouseId = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == queued.PharmacyLocationId)
            .Select(l => (Guid?)l.WarehouseId)
            .FirstOrDefaultAsync(cancellationToken);

        if (warehouseId is not { } warehouse)
        {
            logger.LogDebug(
                "Pharmacy order {OrderId} was queued at location {LocationId}, which has no warehouse; worklists unchanged.",
                queued.PharmacyOrderId, queued.PharmacyLocationId);
            return;
        }

        // Every item this medication could be filled from, not only the preferred product: the
        // shortage is of the medication, and a pharmacist who is out of the preferred brand and
        // holding an alternative is not short.
        var itemIds = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.MedicationConceptId == conceptId && p.IsActive)
            .Select(p => p.InventoryItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (itemIds.Count == 0)
            return;

        cache.Invalidate();

        await evaluator.EvaluateAsync(itemIds, [warehouse], cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
