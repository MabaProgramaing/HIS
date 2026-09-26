using FluentValidation;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Replenishment;

// ---- DTOs --------------------------------------------------------------------------------------

/// <summary>
/// One product a pharmacy location should ask the main store for (spec §11; HIS-076), with the
/// figures it was derived from so a pharmacist can see why — a suggestion nobody can check is one
/// nobody will trust.
/// </summary>
public sealed record ReplenishmentRecommendationDto(
    Guid Id,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    string? BrandNameAr,
    Guid MedicationConceptId,
    string MedicationGenericName,
    Guid InventoryItemId,
    string ItemCode,
    DateOnly RecommendationDate,
    decimal QuantityOnHand,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal ReorderPoint,
    decimal ParQuantity,
    decimal SafetyStock,
    decimal AverageDailyDispensed,
    decimal? CoverDays,
    int? LeadTimeDays,
    decimal RawSuggestedQuantity,
    decimal SuggestedQuantity,
    decimal UnitsPerPackage,
    decimal SuggestedPackages,
    Guid? RequiredManufacturerId,
    string? RequiredManufacturerName,
    Guid? DoseFormItemId,
    string? DoseFormName,
    Guid? StorageConditionItemId,
    string? StorageConditionName,
    bool RequiresColdChain,
    bool IsControlled,
    bool IsHighAlert,
    SubstitutionAcceptability SubstitutionAcceptability,
    SupplyPriority Priority,
    Guid? MedicationShortageId,
    ShortageSeverity? ShortageSeverity,
    Guid? DepartmentRequisitionId,
    string? DepartmentRequisitionNumber,
    DateTimeOffset? RequestedAt,
    DateTimeOffset CalculatedAt);

// ---- The calculation ---------------------------------------------------------------------------

/// <summary>
/// Turns dispensing velocity and Inventory's own planning parameters into "ask the store for this
/// much" (spec §11; HIS-076).
///
/// **Whose numbers these are.** Min/max, safety stock and lead time come from Inventory
/// (<see cref="StockParLevel"/> and the approved supplier relationship) — the pharmacy does not keep
/// a second set to disagree with. Velocity is the pharmacy's own: dispensing units that actually left
/// this pharmacy per day over <see cref="VelocityWindowDays"/>, which is what a pharmacy runs down,
/// not the warehouse issue that filled the shelf.
///
/// **What it deliberately does not do.** No seasonality, no admission or theatre schedule, no supplier
/// pack contract — the same limits <see cref="Inventory.Replenishment.ReplenishmentPlanner"/> states
/// for the purchasing side. Rounding is to the product's own pack size, which the pharmacy does know:
/// asking the store for 7 capsules out of a box of 20 wastes a picker's afternoon.
/// </summary>
public static class PharmacyReplenishmentCalculator
{
    /// <summary>Thirty days of dispensing: long enough to smooth a quiet week, short enough to follow a changing ward.</summary>
    public const int VelocityWindowDays = 30;

    public sealed record Inputs(
        Guid MedicationProductId,
        Guid InventoryItemId,
        decimal QuantityOnHand,
        decimal ReservedQuantity,
        decimal ReorderPoint,
        decimal ParQuantity,
        decimal SafetyStock,
        decimal AverageDailyDispensed,
        int? LeadTimeDays,
        decimal OnOrderQuantity,
        decimal UnitsPerPackage);

    public sealed record Figures(
        decimal AvailableQuantity,
        decimal? CoverDays,
        decimal RawSuggestedQuantity,
        decimal SuggestedQuantity);

    /// <summary>
    /// The §19.1 rule in pharmacy units: below the reorder point, order back up to par plus what will
    /// be dispensed while the store takes to deliver, less what is already coming, rounded up to whole
    /// packs. Returns null when the location is not actually below its reorder point.
    /// </summary>
    public static Figures? Evaluate(Inputs inputs)
    {
        var available = inputs.QuantityOnHand - inputs.ReservedQuantity;

        if (available > inputs.ReorderPoint)
            return null;

        var leadTimeDemand = inputs.LeadTimeDays is { } days
            ? Math.Round(inputs.AverageDailyDispensed * days, 4, MidpointRounding.AwayFromZero)
            : 0m;

        var raw = Math.Round(inputs.ParQuantity + leadTimeDemand - available - inputs.OnOrderQuantity, 4, MidpointRounding.AwayFromZero);

        if (raw <= 0)
            return null;

        var suggested = RoundUpToPackage(raw, inputs.UnitsPerPackage);

        var cover = inputs.AverageDailyDispensed > 0
            ? Math.Round(available / inputs.AverageDailyDispensed, 2, MidpointRounding.AwayFromZero)
            : (decimal?)null;

        return new Figures(available, cover, raw, suggested);
    }

    /// <summary>Whole packs, never less than the shortfall. A pack size of zero or one leaves the quantity alone.</summary>
    public static decimal RoundUpToPackage(decimal quantity, decimal unitsPerPackage)
    {
        if (unitsPerPackage <= 1m)
            return quantity;

        var packs = Math.Ceiling(quantity / unitsPerPackage);

        return packs * unitsPerPackage;
    }
}

// ---- Generation ---------------------------------------------------------------------------------

/// <summary>
/// Recomputes today's recommendations for one pharmacy location, or for every active location
/// (spec §11; HIS-076). Idempotent per location and day: a second run updates the same rows rather
/// than adding a second opinion, and rows already turned into a requisition are left untouched.
/// </summary>
public sealed record GenerateReplenishmentRecommendationsCommand(
    Guid? PharmacyLocationId = null,
    IReadOnlyList<Guid>? MedicationProductIds = null)
    : ICommand<Result<int>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:replenishment:read";

    public string EntityName => "PharmacyReplenishmentRecommendation";
}

public sealed class GenerateReplenishmentRecommendationsCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<GenerateReplenishmentRecommendationsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(GenerateReplenishmentRecommendationsCommand request, CancellationToken cancellationToken)
    {
        var written = await PharmacyReplenishmentGenerator.GenerateAsync(
            dbContext, clock, request.PharmacyLocationId, request.MedicationProductIds, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(written);
    }
}

/// <summary>
/// The generation itself, shared by the command, the nightly job and the dispense listener so all
/// three produce the same rows. Writes to the change tracker; the caller saves.
/// </summary>
public static class PharmacyReplenishmentGenerator
{
    public static async Task<int> GenerateAsync(
        IApplicationDbContext dbContext,
        IDateTimeProvider clock,
        Guid? pharmacyLocationId,
        IReadOnlyList<Guid>? medicationProductIds,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var locationQuery = dbContext.PharmacyLocations.AsNoTracking().Where(l => l.IsActive);

        if (pharmacyLocationId is { } locationId)
            locationQuery = locationQuery.Where(l => l.Id == locationId);

        var locations = await locationQuery.ToListAsync(cancellationToken);

        if (locations.Count == 0)
            return 0;

        var productQuery = dbContext.MedicationProducts.AsNoTracking().Where(p => p.IsActive);

        if (medicationProductIds is { Count: > 0 })
        {
            var ids = medicationProductIds.Distinct().ToList();
            productQuery = productQuery.Where(p => ids.Contains(p.Id));
        }

        var products = await productQuery.ToListAsync(cancellationToken);

        if (products.Count == 0)
            return 0;

        var conceptIds = products.Select(p => p.MedicationConceptId).Distinct().ToList();
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var itemIds = products.Select(p => p.InventoryItemId).Distinct().ToList();
        var warehouseIds = locations.Select(l => l.WarehouseId).Distinct().ToList();

        var parLevels = await dbContext.StockParLevels.AsNoTracking()
            .Where(p => p.IsActive && itemIds.Contains(p.ItemId) && warehouseIds.Contains(p.WarehouseId))
            .ToListAsync(cancellationToken);

        if (parLevels.Count == 0)
            return 0;

        var parByPair = parLevels
            .GroupBy(p => (p.ItemId, p.WarehouseId))
            .ToDictionary(g => g.Key, g => g.First());

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId) && warehouseIds.Contains(b.WarehouseId))
            .Select(b => new { b.ItemId, b.WarehouseId, b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var onHandByPair = balances
            .Where(b => b.StockStatus == StockStatus.Available)
            .GroupBy(b => (b.ItemId, b.WarehouseId))
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

        var reservedByPair = balances
            .Where(b => b.StockStatus == StockStatus.Reserved)
            .GroupBy(b => (b.ItemId, b.WarehouseId))
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

        var velocityByPair = await VelocityAsync(dbContext, now, cancellationToken);
        var leadTimeByItem = await LeadTimeAsync(dbContext, itemIds, cancellationToken);
        var onOrderByPair = await OnOrderAsync(dbContext, itemIds, warehouseIds, cancellationToken);
        var shortages = await ActiveShortagesAsync(dbContext, conceptIds, today, cancellationToken);

        var existing = await dbContext.PharmacyReplenishmentRecommendations
            .Where(r => r.RecommendationDate == today)
            .ToListAsync(cancellationToken);

        var existingByKey = existing.ToDictionary(r => (r.PharmacyLocationId, r.MedicationProductId));
        var written = 0;
        var kept = new HashSet<(Guid, Guid)>();

        foreach (var location in locations)
        {
            foreach (var product in products)
            {
                var pair = (product.InventoryItemId, location.WarehouseId);

                if (!parByPair.TryGetValue(pair, out var par))
                    continue;

                var figures = PharmacyReplenishmentCalculator.Evaluate(new PharmacyReplenishmentCalculator.Inputs(
                    product.Id,
                    product.InventoryItemId,
                    onHandByPair.GetValueOrDefault(pair),
                    reservedByPair.GetValueOrDefault(pair),
                    par.ReorderPoint,
                    par.ParQuantity,
                    par.SafetyStock ?? 0m,
                    velocityByPair.GetValueOrDefault((location.Id, product.Id)),
                    leadTimeByItem.GetValueOrDefault(product.InventoryItemId),
                    onOrderByPair.GetValueOrDefault(pair),
                    product.UnitsPerPackage));

                var key = (location.Id, product.Id);

                if (figures is null)
                    continue;

                kept.Add(key);

                if (!existingByKey.TryGetValue(key, out var recommendation))
                {
                    recommendation = PharmacyReplenishmentRecommendation.Create(
                        location.Id, product.Id, product.InventoryItemId, today, now);

                    dbContext.PharmacyReplenishmentRecommendations.Add(recommendation);
                    existingByKey[key] = recommendation;
                }
                else if (recommendation.IsRequested)
                {
                    // Already asked for: the requisition is the record of what was asked, and its
                    // justification must not be rewritten by a later run.
                    continue;
                }

                recommendation.SetFigures(
                    onHandByPair.GetValueOrDefault(pair),
                    reservedByPair.GetValueOrDefault(pair),
                    par.ReorderPoint,
                    par.ParQuantity,
                    par.SafetyStock ?? 0m,
                    velocityByPair.GetValueOrDefault((location.Id, product.Id)),
                    figures.CoverDays,
                    leadTimeByItem.GetValueOrDefault(product.InventoryItemId),
                    figures.RawSuggestedQuantity,
                    figures.SuggestedQuantity,
                    product.UnitsPerPackage,
                    now);

                var concept = concepts.GetValueOrDefault(product.MedicationConceptId);
                var shortage = shortages.FirstOrDefault(s =>
                    s.MedicationConceptId == product.MedicationConceptId
                    && (s.MedicationProductId is null || s.MedicationProductId == product.Id)
                    && (s.PharmacyLocationId is null || s.PharmacyLocationId == location.Id));

                recommendation.SetConstraints(
                    product.ManufacturerId,
                    concept?.DoseFormItemId,
                    concept?.StorageConditionItemId,
                    concept?.RequiresRefrigeration ?? false,
                    product.SubstitutionAcceptability,
                    PriorityFor(product, concept, shortage),
                    shortage?.Id);

                written++;
            }
        }

        // A row that no longer breaches its reorder point (someone received stock, or the par level
        // changed) stops being a recommendation. Only ones nobody has acted on are withdrawn.
        foreach (var stale in existing.Where(r =>
                     !r.IsRequested
                     && !kept.Contains((r.PharmacyLocationId, r.MedicationProductId))
                     && (pharmacyLocationId is null || r.PharmacyLocationId == pharmacyLocationId)
                     && (medicationProductIds is null || medicationProductIds.Contains(r.MedicationProductId))))
        {
            dbContext.PharmacyReplenishmentRecommendations.Remove(stale);
        }

        return written;
    }

    /// <summary>
    /// How much of each product leaves each pharmacy per day, measured from finalized dispense lines.
    /// SQLite cannot compare a <see cref="DateTimeOffset"/> in SQL, so the window is applied after
    /// materialisation — the codebase's standing convention for dispensing history.
    /// </summary>
    private static async Task<Dictionary<(Guid, Guid), decimal>> VelocityAsync(
        IApplicationDbContext dbContext, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-PharmacyReplenishmentCalculator.VelocityWindowDays);

        var rows = await (
            from line in dbContext.DispenseLines.AsNoTracking()
            join dispense in dbContext.Dispenses.AsNoTracking() on line.DispenseId equals dispense.Id
            where dispense.Status == DispenseStatus.Finalized || dispense.Status == DispenseStatus.PartiallyFinalized
            select new
            {
                dispense.PharmacyLocationId,
                line.MedicationProductId,
                line.Quantity,
                dispense.CreatedAt,
            }).ToListAsync(cancellationToken);

        return rows
            .Where(r => r.CreatedAt >= since)
            .GroupBy(r => (r.PharmacyLocationId, r.MedicationProductId))
            .ToDictionary(
                g => g.Key,
                g => Math.Round(g.Sum(r => r.Quantity) / PharmacyReplenishmentCalculator.VelocityWindowDays, 4, MidpointRounding.AwayFromZero));
    }

    /// <summary>Supplier lead time for the item, from the approved supplier relationship Inventory already keeps.</summary>
    private static async Task<Dictionary<Guid, int?>> LeadTimeAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, CancellationToken cancellationToken)
    {
        var rows = await dbContext.SupplierItems.AsNoTracking()
            .Where(s => itemIds.Contains(s.ItemId) && s.IsApproved && s.LeadTimeDays != null)
            .Select(s => new { s.ItemId, s.LeadTimeDays, s.IsPreferred })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(s => s.ItemId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(s => s.IsPreferred).Select(s => s.LeadTimeDays).First());
    }

    /// <summary>Quantity already on its way to this store on an open requisition, so a second run does not ask twice.</summary>
    private static async Task<Dictionary<(Guid, Guid), decimal>> OnOrderAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, List<Guid> warehouseIds, CancellationToken cancellationToken)
    {
        var openStatuses = new[]
        {
            DepartmentRequisitionStatus.Requested,
            DepartmentRequisitionStatus.PendingExternalApproval,
            DepartmentRequisitionStatus.Approved,
            DepartmentRequisitionStatus.Picking,
            DepartmentRequisitionStatus.Issued,
            DepartmentRequisitionStatus.InTransit,
        };

        var rows = await (
            from line in dbContext.DepartmentRequisitionLines.AsNoTracking()
            join requisition in dbContext.DepartmentRequisitions.AsNoTracking()
                on line.DepartmentRequisitionId equals requisition.Id
            where itemIds.Contains(line.ItemId)
                  && warehouseIds.Contains(requisition.RequestingWarehouseId)
                  && openStatuses.Contains(requisition.Status)
            select new
            {
                line.ItemId,
                requisition.RequestingWarehouseId,
                line.RequestedQuantity,
                line.IssuedQuantity,
                line.UnfulfilledQuantity,
            }).ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => (r.ItemId, r.RequestingWarehouseId))
            .ToDictionary(
                g => g.Key,
                g => g.Sum(r => Math.Max(0m, r.RequestedQuantity - r.IssuedQuantity - r.UnfulfilledQuantity)));
    }

    private static async Task<List<MedicationShortage>> ActiveShortagesAsync(
        IApplicationDbContext dbContext, List<Guid> conceptIds, DateOnly today, CancellationToken cancellationToken) =>
        await dbContext.MedicationShortages.AsNoTracking()
            .Where(s => conceptIds.Contains(s.MedicationConceptId)
                        && s.ResolvedAt == null
                        && s.StartDate <= today
                        && (s.EndDate == null || s.EndDate >= today))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The product's own priority, raised by what the pharmacy knows today: a declared shortage, or a
    /// controlled/high-alert product nobody can substitute their way around.
    /// </summary>
    private static SupplyPriority PriorityFor(MedicationProduct product, MedicationConcept? concept, MedicationShortage? shortage)
    {
        var priority = product.SupplyPriority;

        if (shortage is not null)
        {
            var fromShortage = shortage.Severity switch
            {
                ShortageSeverity.Unavailable or ShortageSeverity.Critical => SupplyPriority.Critical,
                ShortageSeverity.Limited => SupplyPriority.Elevated,
                _ => SupplyPriority.Routine,
            };

            priority = (SupplyPriority)Math.Max((int)priority, (int)fromShortage);
        }

        if (concept is { IsControlled: true } or { IsHighAlert: true })
            priority = (SupplyPriority)Math.Max((int)priority, (int)SupplyPriority.Elevated);

        return priority;
    }
}

// ---- Query --------------------------------------------------------------------------------------

/// <summary>
/// The replenishment worklist for one pharmacy location (spec §11; HIS-076): what is under its
/// reorder point today, why, and what was already requisitioned.
/// </summary>
public sealed record ReplenishmentRecommendationQuery(
    Guid PharmacyLocationId,
    bool IncludeRequested = false,
    bool Recalculate = false)
    : IQuery<Result<IReadOnlyList<ReplenishmentRecommendationDto>>>, IRequirePermission, IPharmacyFacilityScopedQuery
{
    public string PermissionCode => "pharmacy:replenishment:read";

    public Guid? FacilityId { get; set; }
}

public sealed class ReplenishmentRecommendationQueryValidator : AbstractValidator<ReplenishmentRecommendationQuery>
{
    public ReplenishmentRecommendationQueryValidator() => RuleFor(x => x.PharmacyLocationId).NotEmpty();
}

public sealed class ReplenishmentRecommendationQueryHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : IRequestHandler<ReplenishmentRecommendationQuery, Result<IReadOnlyList<ReplenishmentRecommendationDto>>>
{
    public async Task<Result<IReadOnlyList<ReplenishmentRecommendationDto>>> Handle(
        ReplenishmentRecommendationQuery request, CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId, cancellationToken);

        if (location is null)
        {
            return Result.Failure<IReadOnlyList<ReplenishmentRecommendationDto>>(
                Error.NotFound("Replenishment.LocationNotFound", "That pharmacy location does not exist."));
        }

        if (request.Recalculate)
        {
            await PharmacyReplenishmentGenerator.GenerateAsync(dbContext, clock, location.Id, null, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var query = dbContext.PharmacyReplenishmentRecommendations.AsNoTracking()
            .Where(r => r.PharmacyLocationId == location.Id && r.RecommendationDate == today);

        if (!request.IncludeRequested)
            query = query.Where(r => r.DepartmentRequisitionId == null);

        var rows = await (
            from recommendation in query
            join product in dbContext.MedicationProducts.AsNoTracking()
                on recommendation.MedicationProductId equals product.Id
            join concept in dbContext.MedicationConcepts.AsNoTracking()
                on product.MedicationConceptId equals concept.Id
            join item in dbContext.Items.AsNoTracking()
                on recommendation.InventoryItemId equals item.Id
            select new Row(recommendation, product, concept, item.Code))
            .ToListAsync(cancellationToken);

        var manufacturerIds = rows.Select(r => r.Recommendation.RequiredManufacturerId).OfType<Guid>().Distinct().ToList();
        var manufacturers = await dbContext.Manufacturers.AsNoTracking()
            .Where(m => manufacturerIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

        var referenceIds = rows
            .SelectMany(r => new[] { r.Recommendation.DoseFormItemId, r.Recommendation.StorageConditionItemId })
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var referenceNames = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => referenceIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var shortageIds = rows.Select(r => r.Recommendation.MedicationShortageId).OfType<Guid>().Distinct().ToList();
        var shortageSeverities = await dbContext.MedicationShortages.AsNoTracking()
            .Where(s => shortageIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Severity, cancellationToken);

        var dtos = rows
            .OrderByDescending(r => r.Recommendation.Priority)
            .ThenBy(r => r.Recommendation.CoverDays ?? decimal.MaxValue)
            .ThenBy(r => r.Product.BrandNameEn)
            .Select(r => ToDto(r, location.NameEn, manufacturers, referenceNames, shortageSeverities))
            .ToList();

        return Result.Success<IReadOnlyList<ReplenishmentRecommendationDto>>(dtos);
    }

    private sealed record Row(
        PharmacyReplenishmentRecommendation Recommendation,
        MedicationProduct Product,
        MedicationConcept Concept,
        string ItemCode);

    private static ReplenishmentRecommendationDto ToDto(
        Row row,
        string locationName,
        IReadOnlyDictionary<Guid, string> manufacturers,
        IReadOnlyDictionary<Guid, string> referenceNames,
        IReadOnlyDictionary<Guid, ShortageSeverity> shortageSeverities)
    {
        var r = row.Recommendation;

        return new ReplenishmentRecommendationDto(
            r.Id,
            r.PharmacyLocationId,
            locationName,
            r.MedicationProductId,
            row.Product.Code,
            row.Product.BrandNameEn,
            row.Product.BrandNameAr,
            row.Concept.Id,
            row.Concept.GenericNameEn,
            r.InventoryItemId,
            row.ItemCode,
            r.RecommendationDate,
            r.QuantityOnHand,
            r.ReservedQuantity,
            r.QuantityOnHand - r.ReservedQuantity,
            r.ReorderPoint,
            r.ParQuantity,
            r.SafetyStock,
            r.AverageDailyDispensed,
            r.CoverDays,
            r.LeadTimeDays,
            r.RawSuggestedQuantity,
            r.SuggestedQuantity,
            r.UnitsPerPackage,
            r.UnitsPerPackage > 1m ? Math.Round(r.SuggestedQuantity / r.UnitsPerPackage, 2, MidpointRounding.AwayFromZero) : r.SuggestedQuantity,
            r.RequiredManufacturerId,
            r.RequiredManufacturerId is { } manufacturerId ? manufacturers.GetValueOrDefault(manufacturerId) : null,
            r.DoseFormItemId,
            r.DoseFormItemId is { } doseFormId ? referenceNames.GetValueOrDefault(doseFormId) : null,
            r.StorageConditionItemId,
            r.StorageConditionItemId is { } storageId ? referenceNames.GetValueOrDefault(storageId) : null,
            r.RequiresColdChain,
            row.Concept.IsControlled,
            row.Concept.IsHighAlert,
            r.SubstitutionAcceptability,
            r.Priority,
            r.MedicationShortageId,
            r.MedicationShortageId is { } shortageId ? shortageSeverities.GetValueOrDefault(shortageId) : null,
            r.DepartmentRequisitionId,
            r.DepartmentRequisitionNumber,
            r.RequestedAt,
            r.CalculatedAt);
    }
}

// ---- Turning recommendations into a requisition ---------------------------------------------------

public sealed record CreateRequisitionFromRecommendationsCommand(
    Guid PharmacyLocationId,
    IReadOnlyList<Guid> RecommendationIds,
    Guid? SupplyingWarehouseId = null,
    DepartmentRequisitionPriority Priority = DepartmentRequisitionPriority.Routine,
    DateOnly? NeededByDate = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:replenishment:request";

    public string EntityName => "DepartmentRequisition";
}

public sealed class CreateRequisitionFromRecommendationsCommandValidator
    : AbstractValidator<CreateRequisitionFromRecommendationsCommand>
{
    public CreateRequisitionFromRecommendationsCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.RecommendationIds).NotEmpty();
    }
}

/// <summary>
/// One click, one requisition (spec §11): the selected recommendations become the lines of a
/// <see cref="DepartmentRequisition"/> addressed to the store that supplies this pharmacy, each line
/// carrying the product's pharmaceutical constraints as structured fields, and each recommendation
/// pointing back at the document it became.
///
/// Procurement/Inventory still own the document: it is created through
/// <see cref="IInventoryStockGateway"/>, the same port the pharmacy dispenses and reserves through,
/// so the pharmacist acts under a pharmacy permission without the pharmacy writing Inventory's
/// aggregate behind its back.
/// </summary>
public sealed class CreateRequisitionFromRecommendationsCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<CreateRequisitionFromRecommendationsCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRequisitionFromRecommendationsCommand request, CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId, cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.NotFound("Replenishment.LocationNotFound", "That pharmacy location does not exist."));

        var supplyingWarehouseId = request.SupplyingWarehouseId ?? location.SupplyingWarehouseId;

        if (supplyingWarehouseId is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Replenishment.NoSupplyingWarehouse",
                "This pharmacy has no supplying store configured; choose the store to request from."));
        }

        if (supplyingWarehouseId == location.WarehouseId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Replenishment.SameWarehouse", "A pharmacy cannot requisition stock from its own store."));
        }

        var ids = request.RecommendationIds.Distinct().ToList();

        var recommendations = await dbContext.PharmacyReplenishmentRecommendations
            .Where(r => ids.Contains(r.Id))
            .ToListAsync(cancellationToken);

        if (recommendations.Count != ids.Count)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "Replenishment.RecommendationNotFound", "One or more of those recommendations no longer exists."));
        }

        if (recommendations.Any(r => r.PharmacyLocationId != location.Id))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Replenishment.LocationMismatch", "Every recommendation must belong to the pharmacy making the request."));
        }

        if (recommendations.FirstOrDefault(r => r.IsRequested) is { } alreadyRequested)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Replenishment.AlreadyRequested",
                $"That recommendation is already on requisition {alreadyRequested.DepartmentRequisitionNumber}."));
        }

        var lines = recommendations
            .GroupBy(r => r.InventoryItemId)
            .Select(g => new DepartmentRequisitionLineRequest(
                g.Key,
                g.Sum(r => r.SuggestedQuantity),
                g.Select(r => r.RequiredManufacturerId).FirstOrDefault(id => id is not null),
                g.Select(r => r.DoseFormItemId).FirstOrDefault(id => id is not null),
                g.Select(r => r.StorageConditionItemId).FirstOrDefault(id => id is not null),
                g.Any(r => r.RequiresColdChain),
                g.Max(r => r.SubstitutionAcceptability),
                g.Max(r => r.Priority)))
            .ToList();

        var result = await stockGateway.CreateDepartmentRequisitionAsync(
            new DepartmentRequisitionRequest(
                location.WarehouseId,
                supplyingWarehouseId.Value,
                lines,
                request.Priority,
                request.NeededByDate,
                location.WarehouseLocationId,
                currentUserService.UserId,
                request.Notes),
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<Guid>(result.FirstError);

        var requisition = result.Value;
        var now = clock.UtcNow;

        foreach (var recommendation in recommendations)
            recommendation.MarkRequested(requisition.Id, requisition.Number, currentUserService.UserId, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requisition.Id);
    }
}

// ---- Recomputation triggers -----------------------------------------------------------------------

/// <summary>
/// Nightly recalculation for every active pharmacy (spec §11; HIS-076). The day's rows are rewritten
/// against the morning's stock, so the first pharmacist in does not read yesterday's arithmetic.
/// </summary>
public sealed class PharmacyReplenishmentRecommendationJob(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ILogger<PharmacyReplenishmentRecommendationJob> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var written = await PharmacyReplenishmentGenerator.GenerateAsync(dbContext, clock, null, null, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Pharmacy replenishment: {Count} recommendation(s) recalculated.", written);

            return written;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Pharmacy replenishment recalculation failed.");

            return 0;
        }
    }
}

/// <summary>
/// Recomputes the products a dispense just consumed, for the pharmacy that dispensed them (spec §11;
/// HIS-076). Narrow on purpose: a dispense changes the velocity and the on-hand of the handful of
/// products on it, and nothing else, so recalculating the whole location on every dispense would burn
/// a ward round's worth of queries to reach the same answer.
///
/// A failure here never fails the dispense: the recommendation is a planning aid, and the nightly job
/// puts it right either way.
/// </summary>
public sealed class DispenseFinalizedReplenishmentListener(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    ILogger<DispenseFinalizedReplenishmentListener> logger)
    : INotificationHandler<DomainEventNotification<DispenseFinalizedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<DispenseFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var dispenseId = notification.DomainEvent.DispenseId;

        try
        {
            var productIds = await dbContext.DispenseLines.AsNoTracking()
                .Where(l => l.DispenseId == dispenseId)
                .Select(l => l.MedicationProductId)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (productIds.Count == 0)
                return;

            await PharmacyReplenishmentGenerator.GenerateAsync(
                dbContext, clock, notification.DomainEvent.PharmacyLocationId, productIds, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Replenishment recommendations could not be recalculated after dispense {DispenseId}; the nightly run will cover it.",
                dispenseId);
        }
    }
}
