using System.Collections.Concurrent;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Stock;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>The six figures spec §8.1/§9 ask for, in the Inventory item's stock unit, straight from the ledger's read models.</summary>
public sealed record StockQuantitiesDto(
    decimal Available,
    decimal Reserved,
    decimal Quarantined,
    decimal Damaged,
    decimal Expired,
    decimal InTransit);

public sealed record EligibleLotAvailabilityDto(
    Guid StockLotId,
    string LotNumber,
    DateOnly? ExpiryDate,
    Guid? ManufacturerId,
    string? ManufacturerName,
    decimal AvailableQuantity,
    decimal AvailableDispensingUnits,
    bool IsFefoSuggestion,
    bool IsNearExpiry);

/// <summary>
/// A hold placed for a pharmacy order (HIS-074): who the Reserved figure is for. The patient is
/// named only to a caller who may read orders; everyone else sees the order reference alone.
/// </summary>
public sealed record ReservedForOrderDto(
    Guid ReservationId,
    string ReservationNumber,
    Guid PharmacyOrderId,
    string? PatientName,
    string? MedicationDisplay,
    decimal RemainingQuantity,
    string? LotNumber,
    DateTimeOffset? ExpiresAt);

/// <summary>Another pharmacy location that holds eligible stock of the same product, within what the caller may see.</summary>
public sealed record AlternativeLocationAvailabilityDto(
    Guid PharmacyLocationId,
    string LocationCode,
    string LocationNameEn,
    string? LocationNameAr,
    Guid WarehouseId,
    decimal AvailableQuantity,
    decimal AvailableDispensingUnits);

public sealed record ProductAvailabilityDto(
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    string? BrandNameAr,
    Guid MedicationConceptId,
    string MedicationCode,
    string MedicationGenericName,
    Guid InventoryItemId,
    string InventoryItemCode,
    Guid StockUnitOfMeasureId,
    string StockUnitName,
    Guid? DispensingUnitOfMeasureId,
    string? DispensingUnitName,
    StockQuantitiesDto Quantities,
    decimal AvailableDispensingUnits,
    bool IsPreferred,
    IReadOnlyList<EligibleLotAvailabilityDto> EligibleLots,
    IReadOnlyList<AlternativeLocationAvailabilityDto> AlternativeLocations,
    IReadOnlyList<ReservedForOrderDto> ReservedForOrders);

public sealed record PharmacyAvailabilityDto(
    Guid PharmacyLocationId,
    string LocationCode,
    string LocationNameEn,
    Guid WarehouseId,
    DateTimeOffset AsOf,
    IReadOnlyList<ProductAvailabilityDto> Products);

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// Real-time stock of a medication at a pharmacy location (spec §8.1, §9; HIS-072): the six
/// quantities per product, the eligible lots with expiry and manufacturer, and the other pharmacy
/// locations that hold eligible stock. Everything is read from Inventory's own read models --
/// balances, lots, transfers -- and nothing is written; the pharmacy holds no quantity of its own
/// and edits none here. Facility-scoped like the queue board: a restricted caller is shown
/// alternatives only inside their facility.
/// </summary>
public sealed record PharmacyAvailabilityQuery(
    Guid PharmacyLocationId,
    Guid? MedicationConceptId = null,
    Guid? MedicationProductId = null) : IQuery<Result<PharmacyAvailabilityDto>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:stock:read";

    public Guid? FacilityId { get; set; }
}

public sealed class PharmacyAvailabilityQueryValidator : AbstractValidator<PharmacyAvailabilityQuery>
{
    public PharmacyAvailabilityQueryValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x)
            .Must(x => x.MedicationConceptId is not null || x.MedicationProductId is not null)
            .WithMessage("Name the medication (concept) or one product; availability is not listed for a whole location at once.");
    }
}

/// <summary>
/// A 30-second read-through cache for the availability panel (spec §8.1 "real-time" against a
/// board that re-renders on every card): the panel is opened many times a minute for the same
/// medication, and the ledger is the same for all of them. Keyed on location, medication and the
/// facility scope the caller resolved to, so a restricted user never sees another's alternatives.
/// Invalidated by the worklist projector on every Inventory stock event, so a movement shows up at
/// once rather than up to thirty seconds late.
/// </summary>
public interface IPharmacyAvailabilityCache
{
    bool TryGet(string key, out PharmacyAvailabilityDto value);

    void Set(string key, PharmacyAvailabilityDto value);

    void Invalidate();
}

public sealed class PharmacyAvailabilityCache(IDateTimeProvider clock) : IPharmacyAvailabilityCache
{
    public static readonly TimeSpan TimeToLive = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, (DateTimeOffset ExpiresAt, PharmacyAvailabilityDto Value)> _entries = new();

    public bool TryGet(string key, out PharmacyAvailabilityDto value)
    {
        if (_entries.TryGetValue(key, out var entry) && entry.ExpiresAt > clock.UtcNow)
        {
            value = entry.Value;
            return true;
        }

        value = null!;
        return false;
    }

    public void Set(string key, PharmacyAvailabilityDto value)
    {
        _entries[key] = (clock.UtcNow + TimeToLive, value);

        // Bounded: sweep what has expired whenever the table grows, so a busy day cannot grow it forever.
        if (_entries.Count > 512)
        {
            var now = clock.UtcNow;
            foreach (var stale in _entries.Where(e => e.Value.ExpiresAt <= now).Select(e => e.Key).ToList())
                _entries.TryRemove(stale, out _);
        }
    }

    public void Invalidate() => _entries.Clear();
}

public sealed class PharmacyAvailabilityQueryHandler(
    IApplicationDbContext dbContext,
    IPharmacyUnitConversionService unitConversions,
    IPharmacyAvailabilityCache cache,
    IDateTimeProvider clock,
    IOptions<PharmacyOptions> options,
    ICurrentUserService currentUser) : IRequestHandler<PharmacyAvailabilityQuery, Result<PharmacyAvailabilityDto>>
{
    /// <summary>Statuses that count as "quarantined" for the pharmacy: held, not yet inspected, or blocked by a recall.</summary>
    private static readonly StockStatus[] QuarantineStatuses = [StockStatus.Quarantine, StockStatus.PendingInspection, StockStatus.RecallHold];

    private static readonly StockStatus[] DamagedStatuses = [StockStatus.Damaged, StockStatus.Rejected];

    private static readonly StockTransferStatus[] InTransitStatuses = [StockTransferStatus.Dispatched, StockTransferStatus.InTransit];

    public async Task<Result<PharmacyAvailabilityDto>> Handle(PharmacyAvailabilityQuery request, CancellationToken cancellationToken)
    {
        var canReadOrders = currentUser.HasPermission("pharmacy:orders:read");
        var key = $"{request.PharmacyLocationId:N}|{request.MedicationConceptId:N}|{request.MedicationProductId:N}|{request.FacilityId:N}|{canReadOrders}";

        if (cache.TryGet(key, out var cached))
            return Result.Success(cached);

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId)
            .Select(l => new { l.Id, l.Code, l.NameEn, l.WarehouseId })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<PharmacyAvailabilityDto>(Error.NotFound("PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            join item in dbContext.Items.AsNoTracking() on product.InventoryItemId equals item.Id
            join stockUnit in dbContext.UnitsOfMeasure.AsNoTracking() on item.BaseUomId equals stockUnit.Id
            from dispensingUnit in dbContext.UnitsOfMeasure.AsNoTracking().Where(u => u.Id == product.DispensingUnitOfMeasureId).DefaultIfEmpty()
            where product.IsActive
                  && (request.MedicationProductId == null || product.Id == request.MedicationProductId)
                  && (request.MedicationConceptId == null || product.MedicationConceptId == request.MedicationConceptId)
            orderby product.IsPreferred descending, product.BrandNameEn
            select new
            {
                product.Id,
                product.Code,
                product.BrandNameEn,
                product.BrandNameAr,
                product.MedicationConceptId,
                MedicationCode = concept.Code,
                concept.GenericNameEn,
                product.InventoryItemId,
                ItemCode = item.Code,
                item.BaseUomId,
                StockUnitName = stockUnit.Name,
                product.DispensingUnitOfMeasureId,
                DispensingUnitName = dispensingUnit != null ? dispensingUnit.Name : null,
                product.IsPreferred,
            })
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var nearExpiryCutoff = today.AddDays(options.Value.NearExpiryWorklistDays);
        var rows = new List<ProductAvailabilityDto>(products.Count);

        foreach (var product in products)
        {
            var profile = await unitConversions.GetProfileAsync(product.Id, cancellationToken);
            if (profile.IsFailure)
                return Result.Failure<PharmacyAvailabilityDto>(profile.FirstError);

            var quantities = await ReadQuantitiesAsync(product.InventoryItemId, location.WarehouseId, today, cancellationToken);
            var lots = await ReadEligibleLotsAsync(product.InventoryItemId, location.WarehouseId, today, nearExpiryCutoff, profile.Value, cancellationToken);
            var alternatives = await ReadAlternativeLocationsAsync(product.InventoryItemId, location.Id, request.FacilityId, today, profile.Value, cancellationToken);
            var reservedFor = await ReadReservedForOrdersAsync(product.InventoryItemId, location.WarehouseId, canReadOrders, cancellationToken);

            rows.Add(new ProductAvailabilityDto(
                product.Id, product.Code, product.BrandNameEn, product.BrandNameAr,
                product.MedicationConceptId, product.MedicationCode, product.GenericNameEn,
                product.InventoryItemId, product.ItemCode, product.BaseUomId, product.StockUnitName,
                product.DispensingUnitOfMeasureId, product.DispensingUnitName,
                quantities, ToDispensing(profile.Value, quantities.Available), product.IsPreferred, lots, alternatives, reservedFor));
        }

        var dto = new PharmacyAvailabilityDto(location.Id, location.Code, location.NameEn, location.WarehouseId, clock.UtcNow, rows);
        cache.Set(key, dto);

        return Result.Success(dto);
    }

    /// <summary>
    /// The six figures from the balance projection. "Expired" is stock the ledger already moved to
    /// the Expired status plus available stock whose lot date has passed but which nobody has moved
    /// yet -- the pharmacist must see that as unusable either way (spec §10). It is subtracted from
    /// Available for the same reason. In-transit is what is on its way <em>to</em> this warehouse:
    /// dispatched transfers not yet received, in dispatched quantity.
    /// </summary>
    private async Task<StockQuantitiesDto> ReadQuantitiesAsync(Guid itemId, Guid warehouseId, DateOnly today, CancellationToken cancellationToken)
    {
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.QuantityOnHand != 0)
            .Select(b => new { b.StockStatus, b.QuantityOnHand, b.StockLotId })
            .ToListAsync(cancellationToken);

        // Lots that are on the shelf as Available but must not be dispensed: past their expiry, or
        // blocked by a recall. Both come off Available; the first counts as expired, the second as
        // quarantined, which is what a recall hold is to the person at the counter.
        var lotIds = balances.Where(b => b.StockLotId != null).Select(b => b.StockLotId!.Value).Distinct().ToList();
        var flaggedLots = lotIds.Count == 0
            ? []
            : await dbContext.StockLots.AsNoTracking()
                .Where(l => lotIds.Contains(l.Id) && ((l.ExpiryDate != null && l.ExpiryDate < today) || l.IsRecallBlocked))
                .Select(l => new { l.Id, Expired = l.ExpiryDate != null && l.ExpiryDate < today })
                .ToListAsync(cancellationToken);

        var expiredLots = flaggedLots.Where(l => l.Expired).Select(l => l.Id).ToHashSet();
        var unusableLots = flaggedLots.Select(l => l.Id).ToHashSet();

        decimal Sum(Func<StockStatus, bool> status, Func<Guid?, bool>? lot = null) =>
            balances.Where(b => status(b.StockStatus) && (lot is null || lot(b.StockLotId))).Sum(b => b.QuantityOnHand);

        var availableUsable = Sum(s => s == StockStatus.Available, lot => lot is null || !unusableLots.Contains(lot.Value));
        var availableExpired = Sum(s => s == StockStatus.Available, lot => lot is { } id && expiredLots.Contains(id));
        var availableRecalled = Sum(s => s == StockStatus.Available, lot => lot is { } id && unusableLots.Contains(id) && !expiredLots.Contains(id));

        var inTransit = await (
            from transfer in dbContext.StockTransfers.AsNoTracking()
            join line in dbContext.StockTransferLines.AsNoTracking() on transfer.Id equals line.StockTransferId
            where transfer.DestinationWarehouseId == warehouseId && line.ItemId == itemId && InTransitStatuses.Contains(transfer.Status)
            select (decimal?)line.DispatchedQuantity)
            .SumAsync(cancellationToken) ?? 0m;

        inTransit += Sum(s => s == StockStatus.InTransit);

        return new StockQuantitiesDto(
            Available: availableUsable,
            Reserved: Sum(s => s == StockStatus.Reserved),
            Quarantined: Sum(QuarantineStatuses.Contains) + availableRecalled,
            Damaged: Sum(DamagedStatuses.Contains),
            Expired: Sum(s => s == StockStatus.Expired) + availableExpired,
            InTransit: inTransit);
    }

    private async Task<IReadOnlyList<EligibleLotAvailabilityDto>> ReadEligibleLotsAsync(
        Guid itemId, Guid warehouseId, DateOnly today, DateOnly nearExpiryCutoff, ProductUnitProfile profile, CancellationToken cancellationToken)
    {
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.StockStatus == StockStatus.Available
                        && b.StockLotId != null && b.QuantityOnHand > 0)
            .GroupBy(b => b.StockLotId!.Value)
            .Select(g => new { StockLotId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
            return [];

        var lotIds = balances.Select(b => b.StockLotId).ToList();

        var lots = await (
            from lot in dbContext.StockLots.AsNoTracking()
            from manufacturer in dbContext.Manufacturers.AsNoTracking().Where(m => m.Id == lot.ManufacturerId).DefaultIfEmpty()
            where lotIds.Contains(lot.Id) && !lot.IsRecallBlocked && (lot.ExpiryDate == null || lot.ExpiryDate >= today)
            select new { lot.Id, lot.LotNumber, lot.ExpiryDate, lot.ManufacturerId, ManufacturerName = manufacturer != null ? manufacturer.Name : null })
            .ToListAsync(cancellationToken);

        // FEFO: earliest expiry first, undated last -- the same order the dispense's lot suggestion uses.
        return lots
            .Join(balances, l => l.Id, b => b.StockLotId, (l, b) => (Lot: l, b.Quantity))
            .OrderBy(x => x.Lot.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(x => x.Lot.LotNumber)
            .Select((x, index) => new EligibleLotAvailabilityDto(
                x.Lot.Id, x.Lot.LotNumber, x.Lot.ExpiryDate, x.Lot.ManufacturerId, x.Lot.ManufacturerName,
                x.Quantity, ToDispensing(profile, x.Quantity), index == 0,
                x.Lot.ExpiryDate is { } expiry && expiry <= nearExpiryCutoff))
            .ToList();
    }

    /// <summary>
    /// Other pharmacy locations with eligible stock of the same item, restricted to the caller's
    /// facility when the scope behaviour set one. Eligible means available, not recall-blocked and
    /// not expired -- the same test as the lots above, so a location is never offered for stock the
    /// pharmacist could not actually draw on.
    /// </summary>
    private async Task<IReadOnlyList<AlternativeLocationAvailabilityDto>> ReadAlternativeLocationsAsync(
        Guid itemId, Guid thisLocationId, Guid? facilityId, DateOnly today, ProductUnitProfile profile, CancellationToken cancellationToken)
    {
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.IsActive && l.Id != thisLocationId)
            .Where(l => facilityId == null || dbContext.Warehouses.Any(w => w.Id == l.WarehouseId && w.FacilityId == facilityId))
            .Select(l => new { l.Id, l.Code, l.NameEn, l.NameAr, l.WarehouseId })
            .ToListAsync(cancellationToken);

        if (locations.Count == 0)
            return [];

        var warehouseIds = locations.Select(l => l.WarehouseId).Distinct().ToList();

        var eligible = await (
            from balance in dbContext.StockBalances.AsNoTracking()
            join lot in dbContext.StockLots.AsNoTracking() on balance.StockLotId equals lot.Id into lots
            from lot in lots.DefaultIfEmpty()
            where balance.ItemId == itemId && warehouseIds.Contains(balance.WarehouseId)
                  && balance.StockStatus == StockStatus.Available && balance.QuantityOnHand > 0
                  && (lot == null || (!lot.IsRecallBlocked && (lot.ExpiryDate == null || lot.ExpiryDate >= today)))
            group balance by balance.WarehouseId into g
            select new { WarehouseId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        var byWarehouse = eligible.ToDictionary(e => e.WarehouseId, e => e.Quantity);

        return locations
            .Where(l => byWarehouse.TryGetValue(l.WarehouseId, out var quantity) && quantity > 0)
            .Select(l => new AlternativeLocationAvailabilityDto(
                l.Id, l.Code, l.NameEn, l.NameAr, l.WarehouseId, byWarehouse[l.WarehouseId], ToDispensing(profile, byWarehouse[l.WarehouseId])))
            .OrderByDescending(a => a.AvailableQuantity)
            .ThenBy(a => a.LocationNameEn)
            .ToList();
    }

    /// <summary>The live pharmacy holds on this item at this warehouse -- what the Reserved figure is made of (HIS-074).</summary>
    private async Task<IReadOnlyList<ReservedForOrderDto>> ReadReservedForOrdersAsync(
        Guid itemId, Guid warehouseId, bool canReadOrders, CancellationToken cancellationToken)
    {
        var holds = await dbContext.StockReservations.AsNoTracking()
            .Where(r => r.ItemId == itemId && r.WarehouseId == warehouseId && r.Status == ReservationStatus.Active
                        && r.SourceReferenceType == "PharmacyOrder" && r.SourceReferenceId != null)
            .Select(r => new { r.Id, r.Number, OrderId = r.SourceReferenceId!.Value, Remaining = r.Quantity - r.ConsumedQuantity, r.StockLotId, r.ExpiresAt })
            .ToListAsync(cancellationToken);

        if (holds.Count == 0)
            return [];

        var orderIds = holds.Select(h => h.OrderId).ToList();
        var lotIds = holds.Where(h => h.StockLotId != null).Select(h => h.StockLotId!.Value).Distinct().ToList();

        var lots = lotIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.StockLots.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);

        var orders = canReadOrders
            ? await (
                from order in dbContext.PharmacyOrders.AsNoTracking()
                join patient in dbContext.Patients.AsNoTracking() on order.PatientId equals patient.Id
                where orderIds.Contains(order.Id)
                select new { order.Id, order.MedicationDisplay, PatientName = patient.Name.FirstName + " " + patient.Name.LastName })
                .ToDictionaryAsync(o => o.Id, cancellationToken)
            : null;

        return holds
            .OrderBy(h => h.ExpiresAt ?? DateTimeOffset.MaxValue)
            .Select(h =>
            {
                var order = orders?.GetValueOrDefault(h.OrderId);
                return new ReservedForOrderDto(
                    h.Id, h.Number, h.OrderId, order?.PatientName, order?.MedicationDisplay, h.Remaining,
                    h.StockLotId is { } lot ? lots.GetValueOrDefault(lot) : null, h.ExpiresAt);
            })
            .ToList();
    }

    private decimal ToDispensing(ProductUnitProfile profile, decimal stockQuantity)
    {
        var converted = unitConversions.Convert(profile, stockQuantity, profile.StockUnitOfMeasureId, profile.DefaultUnitOfMeasureId);
        return converted.IsSuccess ? converted.Value : stockQuantity;
    }
}


// ---- By Inventory item (Item 360) ------------------------------------------------------------

/// <summary>
/// The same availability for one Inventory item at every pharmacy location that stocks it -- what
/// Item 360 (HIS-064) shows for a medication item. Locations are the caller's facility-scoped set;
/// each entry is the location's own <see cref="PharmacyAvailabilityDto"/>, so the panel component
/// renders it unchanged.
/// </summary>
public sealed record PharmacyItemAvailabilityQuery(Guid InventoryItemId)
    : IQuery<Result<IReadOnlyList<PharmacyAvailabilityDto>>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:stock:read";

    public Guid? FacilityId { get; set; }
}

public sealed class PharmacyItemAvailabilityQueryHandler(IApplicationDbContext dbContext, ISender sender)
    : IRequestHandler<PharmacyItemAvailabilityQuery, Result<IReadOnlyList<PharmacyAvailabilityDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyAvailabilityDto>>> Handle(
        PharmacyItemAvailabilityQuery request, CancellationToken cancellationToken)
    {
        var productId = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.InventoryItemId == request.InventoryItemId && p.IsActive)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (productId is null)
            return Result.Success<IReadOnlyList<PharmacyAvailabilityDto>>([]);

        var locationIds = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.IsActive)
            .Where(l => request.FacilityId == null || dbContext.Warehouses.Any(w => w.Id == l.WarehouseId && w.FacilityId == request.FacilityId))
            .Where(l => dbContext.StockBalances.Any(b => b.ItemId == request.InventoryItemId && b.WarehouseId == l.WarehouseId && b.QuantityOnHand != 0))
            .OrderBy(l => l.NameEn)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        var rows = new List<PharmacyAvailabilityDto>(locationIds.Count);

        foreach (var locationId in locationIds)
        {
            var one = await sender.Send(
                new PharmacyAvailabilityQuery(locationId, MedicationProductId: productId) { FacilityId = request.FacilityId },
                cancellationToken);

            if (one.IsFailure)
                return Result.Failure<IReadOnlyList<PharmacyAvailabilityDto>>(one.FirstError);

            rows.Add(one.Value);
        }

        return Result.Success<IReadOnlyList<PharmacyAvailabilityDto>>(rows);
    }
}
