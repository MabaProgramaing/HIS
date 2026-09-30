using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Policy ----------------------------------------------------------------------------------

public sealed record LotSelectionPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    int ShelfLifeMarginDays,
    bool AllowLotOverride,
    bool AllowShortShelfLifeOverride,
    // Where the values came from: "Facility" (its own row), "Enterprise" (the default row) or "BuiltIn".
    string Source);

/// <summary>The lot selection policy in force for a facility (spec §10): its own row, else the enterprise default, else the built-in values.</summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record GetLotSelectionPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<LotSelectionPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class GetLotSelectionPolicyQueryHandler(ILotSelectionPolicyResolver resolver)
    : IRequestHandler<GetLotSelectionPolicyQuery, Result<LotSelectionPolicyDto>>
{
    public async Task<Result<LotSelectionPolicyDto>> Handle(GetLotSelectionPolicyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await resolver.ResolveAsync(request.FacilityId, cancellationToken));
}

/// <summary>Creates or updates the policy for a facility (null = the enterprise default). A governance grant: the same one that configures locations.</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SaveLotSelectionPolicyCommand(
    Guid? FacilityId,
    int ShelfLifeMarginDays,
    bool AllowLotOverride,
    bool AllowShortShelfLifeOverride) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:locations:write";

    public string EntityName => "LotSelectionPolicy";

    public string? EntityId => FacilityId?.ToString();
}

public sealed class SaveLotSelectionPolicyCommandValidator : AbstractValidator<SaveLotSelectionPolicyCommand>
{
    public SaveLotSelectionPolicyCommandValidator()
    {
        RuleFor(x => x.ShelfLifeMarginDays).InclusiveBetween(0, 365);
    }
}

public sealed class SaveLotSelectionPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveLotSelectionPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveLotSelectionPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId)
        {
            var facilityExists = await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken);

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("LotSelectionPolicy.InvalidFacility", "The facility does not exist."));
        }

        var existing = await dbContext.LotSelectionPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId, cancellationToken);

        try
        {
            if (existing is null)
            {
                existing = LotSelectionPolicy.Create(
                    request.FacilityId, request.ShelfLifeMarginDays, request.AllowLotOverride, request.AllowShortShelfLifeOverride);
                await unitOfWork.Repository<LotSelectionPolicy>().AddAsync(existing, cancellationToken);
            }
            else
            {
                existing.Update(request.ShelfLifeMarginDays, request.AllowLotOverride, request.AllowShortShelfLifeOverride);
                existing.Activate();
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("LotSelectionPolicy.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

public interface ILotSelectionPolicyResolver
{
    Task<LotSelectionPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class LotSelectionPolicyResolver(IApplicationDbContext dbContext) : ILotSelectionPolicyResolver
{
    public async Task<LotSelectionPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.LotSelectionPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault(p => p.FacilityId != null && p.FacilityId == facilityId)
                  ?? rows.FirstOrDefault(p => p.FacilityId == null);

        if (row is null)
        {
            var (margin, allowOverride, allowShort) = LotSelectionPolicy.BuiltIn;
            return new LotSelectionPolicyDto(null, null, margin, allowOverride, allowShort, "BuiltIn");
        }

        return new LotSelectionPolicyDto(
            row.Id, row.FacilityId, row.ShelfLifeMarginDays, row.AllowLotOverride, row.AllowShortShelfLifeOverride,
            row.FacilityId is null ? "Enterprise" : "Facility");
    }
}

// ---- Suggestion ------------------------------------------------------------------------------

public enum LotBlockReason
{
    None = 0,

    /// <summary>The lot expires before the treatment plus the policy margin would end.</summary>
    RemainingShelfLifeTooShort = 1,

    /// <summary>
    /// A pharmacist has not accepted this lot yet, or refused it (HIS-077). Unlike a short shelf
    /// life, no policy override reaches this one: the point of the check is that nobody dispenses
    /// the lot until the acceptance is recorded.
    /// </summary>
    PendingPharmaceuticalAcceptance = 2,

    /// <summary>
    /// The lot sat through a temperature excursion nobody has judged yet, or one judged to have
    /// compromised it (HIS-080). No override reaches this either: whether a vaccine survived a warm
    /// fridge is a stability assessment, not a preference.
    /// </summary>
    ColdChainExcursion = 3,
}

public sealed record LotSuggestionDto(
    Guid StockLotId,
    string LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset ReceivedAt,
    Guid? ManufacturerId,
    string? ManufacturerName,
    decimal AvailableQuantity,
    decimal AvailableDispensingUnits,
    int Rank,
    bool IsSuggested,
    bool IsEligible,
    LotBlockReason BlockReason,
    int? RemainingShelfLifeDays);

/// <summary>
/// The candidate lots for a product at a location and what the policy says about each (spec §10):
/// only available, un-recalled, un-expired stock is a candidate at all (quarantined, damaged and
/// expired lots are not listed -- they are not choices); ordered by the medication's rule; one is
/// the suggestion; those that would leave the patient short of shelf life are blocked, and say by
/// how much. The same evaluation the dispense enforces, so what the pharmacist sees is what will be
/// accepted.
/// </summary>
public sealed record LotSuggestionsDto(
    Guid MedicationProductId,
    Guid PharmacyLocationId,
    LotSelectionRule Rule,
    int? TreatmentDurationDays,
    int ShelfLifeMarginDays,
    int RequiredShelfLifeDays,
    bool AllowLotOverride,
    bool AllowShortShelfLifeOverride,
    Guid? SuggestedStockLotId,
    IReadOnlyList<LotSuggestionDto> Lots);

public sealed record SuggestLotsQuery(Guid MedicationProductId, Guid PharmacyLocationId, Guid? PharmacyOrderId = null)
    : IQuery<Result<LotSuggestionsDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class SuggestLotsQueryValidator : AbstractValidator<SuggestLotsQuery>
{
    public SuggestLotsQueryValidator()
    {
        RuleFor(x => x.MedicationProductId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
    }
}

public sealed class SuggestLotsQueryHandler(ILotSelectionService lotSelection)
    : IRequestHandler<SuggestLotsQuery, Result<LotSuggestionsDto>>
{
    public Task<Result<LotSuggestionsDto>> Handle(SuggestLotsQuery request, CancellationToken cancellationToken) =>
        lotSelection.EvaluateAsync(request.MedicationProductId, request.PharmacyLocationId, request.PharmacyOrderId, cancellationToken);
}

/// <summary>The one evaluation both the suggestion screen and the dispense use (spec §10).</summary>
public interface ILotSelectionService
{
    Task<Result<LotSuggestionsDto>> EvaluateAsync(
        Guid medicationProductId, Guid pharmacyLocationId, Guid? pharmacyOrderId, CancellationToken cancellationToken);
}

public sealed class LotSelectionService(
    IApplicationDbContext dbContext,
    IPharmacyUnitConversionService unitConversions,
    ILotSelectionPolicyResolver policyResolver,
    IPharmaceuticalAcceptanceGate acceptanceGate,
    IColdChainGate coldChainGate,
    IDateTimeProvider clock) : ILotSelectionService
{
    public async Task<Result<LotSuggestionsDto>> EvaluateAsync(
        Guid medicationProductId, Guid pharmacyLocationId, Guid? pharmacyOrderId, CancellationToken cancellationToken)
    {
        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == medicationProductId)
            .Join(dbContext.MedicationConcepts.AsNoTracking(), p => p.MedicationConceptId, c => c.Id,
                (p, c) => new { p.Id, p.InventoryItemId, c.LotSelectionRule })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<LotSuggestionsDto>(Error.NotFound("MedicationProduct.NotFound", "The requested product does not exist."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == pharmacyLocationId)
            .Select(l => new { l.WarehouseId, FacilityId = dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault() })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<LotSuggestionsDto>(Error.NotFound("PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));

        var policy = await policyResolver.ResolveAsync(location.FacilityId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // The treatment the lot must outlast: the order's own dates when it has both, else nothing
        // beyond the margin -- an open-ended order cannot be measured against a shelf life.
        int? durationDays = null;

        if (pharmacyOrderId is { } orderId)
        {
            var order = await dbContext.PharmacyOrders.AsNoTracking()
                .Where(o => o.Id == orderId)
                .Select(o => new { o.StartDate, o.EndDate })
                .FirstOrDefaultAsync(cancellationToken);

            if (order?.EndDate is { } end)
                durationDays = Math.Max(0, end.DayNumber - Math.Max(order.StartDate.DayNumber, today.DayNumber));
        }

        var requiredShelfLife = (durationDays ?? 0) + policy.ShelfLifeMarginDays;

        var profile = await unitConversions.GetProfileAsync(product.Id, cancellationToken);
        if (profile.IsFailure)
            return Result.Failure<LotSuggestionsDto>(profile.FirstError);

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == product.InventoryItemId && b.WarehouseId == location.WarehouseId
                        && b.StockStatus == StockStatus.Available && b.StockLotId != null && b.QuantityOnHand > 0)
            .GroupBy(b => b.StockLotId!.Value)
            .Select(g => new { StockLotId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        var lotIds = balances.Select(b => b.StockLotId).ToList();

        var lots = lotIds.Count == 0
            ? []
            : await (
                from lot in dbContext.StockLots.AsNoTracking()
                from manufacturer in dbContext.Manufacturers.AsNoTracking().Where(m => m.Id == lot.ManufacturerId).DefaultIfEmpty()
                where lotIds.Contains(lot.Id) && !lot.IsRecallBlocked && (lot.ExpiryDate == null || lot.ExpiryDate >= today)
                select new
                {
                    lot.Id, lot.LotNumber, lot.ExpiryDate, lot.CreatedAt, lot.ManufacturerId,
                    ManufacturerName = manufacturer != null ? manufacturer.Name : null,
                })
                .ToListAsync(cancellationToken);

        var candidates = lots
            .Join(balances, l => l.Id, b => b.StockLotId, (l, b) => (Lot: l, b.Quantity))
            .ToList();

        // Ordering by rule. FEFO: soonest expiry, undated last. FIFO: earliest received. A specific-lot
        // rule still ranks (FEFO) so the list reads sensibly, but suggests nothing.
        var ordered = product.LotSelectionRule switch
        {
            LotSelectionRule.Fifo => candidates.OrderBy(c => c.Lot.CreatedAt).ThenBy(c => c.Lot.LotNumber).ToList(),
            _ => candidates.OrderBy(c => c.Lot.ExpiryDate ?? DateOnly.MaxValue).ThenBy(c => c.Lot.LotNumber).ToList(),
        };

        // Lots a pharmacist has not accepted (HIS-077). Checked here rather than in each caller so
        // suggestion, dispensing and the availability panel cannot disagree about what is usable.
        var candidateLotIds = ordered.Select(c => c.Lot.Id).ToList();
        var awaitingAcceptance = await acceptanceGate.BlockedLotsAsync(candidateLotIds, cancellationToken);

        // Lots held by an unresolved (or adverse) cold-chain review (HIS-080).
        var coldChainHeld = await coldChainGate.BlockedLotsAsync(candidateLotIds, cancellationToken);

        var rows = new List<LotSuggestionDto>(ordered.Count);
        Guid? suggested = null;

        for (var index = 0; index < ordered.Count; index++)
        {
            var (lot, quantity) = ordered[index];
            int? remaining = lot.ExpiryDate is { } expiry ? expiry.DayNumber - today.DayNumber : null;
            var pendingAcceptance = awaitingAcceptance.Contains(lot.Id);
            var coldChainBlocked = coldChainHeld.Contains(lot.Id);
            var blocked = pendingAcceptance || coldChainBlocked || (remaining is { } days && days < requiredShelfLife);

            var isSuggested = !blocked && suggested is null && product.LotSelectionRule != LotSelectionRule.SpecificLotRequired;
            if (isSuggested)
                suggested = lot.Id;

            var converted = unitConversions.Convert(profile.Value, quantity, profile.Value.StockUnitOfMeasureId, profile.Value.DefaultUnitOfMeasureId);

            rows.Add(new LotSuggestionDto(
                lot.Id, lot.LotNumber, lot.ExpiryDate, lot.CreatedAt, lot.ManufacturerId, lot.ManufacturerName,
                quantity, converted.IsSuccess ? converted.Value : quantity,
                index + 1, isSuggested, IsEligible: !blocked,
                pendingAcceptance
                    ? LotBlockReason.PendingPharmaceuticalAcceptance
                    : coldChainBlocked
                        ? LotBlockReason.ColdChainExcursion
                        : blocked ? LotBlockReason.RemainingShelfLifeTooShort : LotBlockReason.None,
                remaining));
        }

        return Result.Success(new LotSuggestionsDto(
            product.Id, pharmacyLocationId, product.LotSelectionRule, durationDays, policy.ShelfLifeMarginDays, requiredShelfLife,
            policy.AllowLotOverride, policy.AllowShortShelfLifeOverride, suggested, rows));
    }
}
