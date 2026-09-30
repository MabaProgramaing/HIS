using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Substitution;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Shortages;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ShortageAlternativeDto(
    Guid AlternativeConceptId,
    string AlternativeName,
    MedicationAlternativeType AlternativeType,
    int Rank,
    bool RequiresPrescriberApproval,
    bool IsAlsoShort);

public sealed record MedicationShortageDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationName,
    string MedicationCode,
    Guid? MedicationProductId,
    string? ProductBrandName,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    ShortageSeverity Severity,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly? ExpectedResolutionDate,
    Guid ReasonItemId,
    string? ReasonName,
    string? Source,
    string? Guidance,
    Guid DeclaredByUserId,
    string DeclaredByName,
    DateTimeOffset DeclaredAt,
    bool IsResolved,
    IReadOnlyList<ShortageAlternativeDto> Alternatives);

/// <summary>
/// One row of the shortage board (spec §40): the declared shortage, what is physically left, how long
/// that lasts at the recent rate of use against how long a delivery takes (§46.3, HIS-052), the open
/// orders it will bite, and whether there is anywhere to send them.
/// </summary>
/// <param name="CoverDays">On-hand across the shortage's locations over their combined daily issues; null when nothing was issued in the window.</param>
/// <param name="SupplierLeadTimeDays">The shortest measured lead time among the medication's products; null when none has been received lately.</param>
public sealed record ShortageBoardRowDto(
    MedicationShortageDto Shortage,
    decimal OnHandQuantity,
    int OpenOrderCount,
    int AffectedPatientCount,
    bool HasUsableAlternative,
    decimal? CoverDays,
    int? SupplierLeadTimeDays,
    StockCoverStatus CoverStatus,
    /// <summary>Alternatives that are in stock and that the hospital's rules do not forbid (HIS-097).</summary>
    int EligibleAlternativeCount,
    /// <summary>
    /// A shortage with open orders and nothing anybody may dispense instead. The row that needs a
    /// person rather than a screen — and the one a board that only counts alternatives hides.
    /// </summary>
    bool IsUnresolved);

// ---- Reading -----------------------------------------------------------------------------------

public sealed record ListShortagesQuery(
    Guid? MedicationConceptId = null,
    Guid? PharmacyLocationId = null,
    bool ActiveOnly = true,
    int Limit = 100) : IQuery<Result<IReadOnlyList<MedicationShortageDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:shortages:read";
}

internal static class ShortageReader
{
    internal static async Task<List<MedicationShortageDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<MedicationShortage> query, CancellationToken cancellationToken)
    {
        var shortages = await query.ToListAsync(cancellationToken);

        if (shortages.Count == 0)
            return [];

        var conceptIds = shortages.Select(s => s.MedicationConceptId).Distinct().ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.GenericNameEn, c.StrengthDisplay })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        // Alternatives are read for the shorted medications, then filtered per row -- one query rather
        // than one per shortage.
        var alternatives = await dbContext.MedicationAlternatives.AsNoTracking()
            .Where(a => a.IsActive && conceptIds.Contains(a.MedicationConceptId))
            .ToListAsync(cancellationToken);

        var alternativeConceptIds = alternatives.Select(a => a.AlternativeConceptId).Distinct().ToList();

        var alternativeNames = alternativeConceptIds.Count == 0
            ? []
            : await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => alternativeConceptIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        // An alternative that is itself short is not an alternative, and the board has to say so.
        var shortAlternatives = alternativeConceptIds.Count == 0
            ? []
            : await dbContext.MedicationShortages.AsNoTracking()
                .Where(s => s.EndDate == null && alternativeConceptIds.Contains(s.MedicationConceptId))
                .Select(s => s.MedicationConceptId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var productIds = shortages.Where(s => s.MedicationProductId is not null)
            .Select(s => s.MedicationProductId!.Value).Distinct().ToList();
        var products = productIds.Count == 0
            ? []
            : await dbContext.MedicationProducts.AsNoTracking()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.BrandNameEn, cancellationToken);

        var locationIds = shortages.Where(s => s.PharmacyLocationId is not null)
            .Select(s => s.PharmacyLocationId!.Value).Distinct().ToList();
        var locations = locationIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var reasonIds = shortages.Select(s => s.ReasonItemId).Distinct().ToList();
        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = shortages.Select(s => s.DeclaredByUserId).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        return shortages.Select(shortage =>
        {
            var concept = concepts.GetValueOrDefault(shortage.MedicationConceptId);

            return new MedicationShortageDto(
                shortage.Id,
                shortage.MedicationConceptId,
                concept is null
                    ? string.Empty
                    : concept.StrengthDisplay is null
                        ? concept.GenericNameEn
                        : $"{concept.GenericNameEn} {concept.StrengthDisplay}",
                concept?.Code ?? string.Empty,
                shortage.MedicationProductId,
                shortage.MedicationProductId is { } productId ? products.GetValueOrDefault(productId) : null,
                shortage.PharmacyLocationId,
                shortage.PharmacyLocationId is { } locationId ? locations.GetValueOrDefault(locationId) : null,
                shortage.Severity,
                shortage.StartDate,
                shortage.EndDate,
                shortage.ExpectedResolutionDate,
                shortage.ReasonItemId,
                reasons.GetValueOrDefault(shortage.ReasonItemId),
                shortage.Source,
                shortage.Guidance,
                shortage.DeclaredByUserId,
                users.GetValueOrDefault(shortage.DeclaredByUserId, string.Empty),
                shortage.DeclaredAt,
                shortage.IsResolved,
                alternatives
                    .Where(a => a.MedicationConceptId == shortage.MedicationConceptId)
                    .OrderBy(a => a.Rank)
                    .Select(a => new ShortageAlternativeDto(
                        a.AlternativeConceptId,
                        alternativeNames.GetValueOrDefault(a.AlternativeConceptId, string.Empty),
                        a.AlternativeType,
                        a.Rank,
                        a.RequiresPrescriberApproval,
                        shortAlternatives.Contains(a.AlternativeConceptId)))
                    .ToList());
        }).ToList();
    }
}

public sealed class ListShortagesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListShortagesQuery, Result<IReadOnlyList<MedicationShortageDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationShortageDto>>> Handle(
        ListShortagesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationShortages.AsNoTracking();

        if (request.MedicationConceptId is { } conceptId)
            query = query.Where(s => s.MedicationConceptId == conceptId);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(s => s.PharmacyLocationId == null || s.PharmacyLocationId == locationId);

        if (request.ActiveOnly)
            query = query.Where(s => s.EndDate == null);

        var rows = await ShortageReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), cancellationToken);

        var sorted = rows
            .OrderByDescending(s => s.Severity)
            .ThenBy(s => s.MedicationName)
            .ToList();

        return Result.Success<IReadOnlyList<MedicationShortageDto>>(sorted);
    }
}

/// <summary>
/// The shortage board (spec §40): every live shortage with the cover left, the orders it will bite and
/// whether there is a usable alternative. Stock comes from Inventory through the gateway -- pharmacy
/// still holds no quantity of its own, so this is a live answer rather than a cached one.
/// </summary>
public sealed record GetShortageBoardQuery(Guid? PharmacyLocationId = null)
    : IQuery<Result<IReadOnlyList<ShortageBoardRowDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:shortages:read";
}

public sealed class GetShortageBoardQueryHandler(IApplicationDbContext dbContext, IInventoryStockGateway stockGateway)
    : IRequestHandler<GetShortageBoardQuery, Result<IReadOnlyList<ShortageBoardRowDto>>>
{
    public async Task<Result<IReadOnlyList<ShortageBoardRowDto>>> Handle(
        GetShortageBoardQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationShortages.AsNoTracking().Where(s => s.EndDate == null);

        if (request.PharmacyLocationId is { } filterLocationId)
            query = query.Where(s => s.PharmacyLocationId == null || s.PharmacyLocationId == filterLocationId);

        var shortages = await ShortageReader.BuildAsync(dbContext, query, cancellationToken);

        if (shortages.Count == 0)
            return Result.Success<IReadOnlyList<ShortageBoardRowDto>>([]);

        var conceptIds = shortages.Select(s => s.MedicationConceptId).Distinct().ToList();

        var openOrders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationConceptId != null
                        && conceptIds.Contains(o.MedicationConceptId.Value)
                        && o.Status != PharmacyOrderStatus.Dispensed
                        && o.Status != PharmacyOrderStatus.Cancelled
                        && o.Status != PharmacyOrderStatus.Rejected)
            .Select(o => new { ConceptId = o.MedicationConceptId!.Value, o.PatientId })
            .ToListAsync(cancellationToken);

        var facilityId = request.PharmacyLocationId is { } boardLocationId
            ? await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => l.Id == boardLocationId)
                .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = new List<ShortageBoardRowDto>();

        foreach (var shortage in shortages)
        {
            var cover = await CoverAsync(shortage, request.PharmacyLocationId, cancellationToken);

            var orders = openOrders.Where(o => o.ConceptId == shortage.MedicationConceptId).ToList();

            // "Has an alternative" is not the same as "has one anybody may dispense": a hospital that
            // forbids therapeutic interchange for this class has no answer here, and the board has to
            // say so rather than showing a number that sends a pharmacist down a dead end.
            var eligible = 0;

            foreach (var alternative in shortage.Alternatives.Where(a => !a.IsAlsoShort))
            {
                var decision = await SubstitutionGate.ResolveAsync(
                    dbContext,
                    shortage.MedicationConceptId,
                    alternative.AlternativeConceptId,
                    alternative.AlternativeType,
                    alternative.RequiresPrescriberApproval,
                    facilityId,
                    today,
                    cancellationToken);

                if (decision.Decision is not SubstitutionDecision.Forbidden)
                    eligible++;
            }

            rows.Add(new ShortageBoardRowDto(
                shortage,
                cover.OnHand,
                orders.Count,
                orders.Select(o => o.PatientId).Distinct().Count(),
                shortage.Alternatives.Any(a => !a.IsAlsoShort),
                cover.CoverDays,
                cover.LeadTimeDays,
                cover.Status,
                eligible,
                eligible == 0 && orders.Count > 0));
        }

        // Unresolved first: patients are waiting on those and nobody can act from the screen alone.
        return Result.Success<IReadOnlyList<ShortageBoardRowDto>>(
            rows.OrderByDescending(r => r.IsUnresolved)
                .ThenByDescending(r => r.Shortage.Severity)
                .ThenBy(r => r.Shortage.MedicationName)
                .ToList());
    }

    private sealed record ConceptCover(decimal OnHand, decimal? CoverDays, int? LeadTimeDays, StockCoverStatus Status);

    /// <summary>
    /// The shortage's stock position through Inventory's own cover reader: on-hand and daily issues
    /// summed over every product of the medication at every location the shortage covers, the cover
    /// taken on the sums (a shortage is one medication, not one shelf), and the shortest lead time
    /// among its products -- the medication can in principle be had that fast.
    /// </summary>
    private async Task<ConceptCover> CoverAsync(
        MedicationShortageDto shortage, Guid? filterLocationId, CancellationToken cancellationToken)
    {
        var itemIds = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.IsActive
                        && p.MedicationConceptId == shortage.MedicationConceptId
                        && (shortage.MedicationProductId == null || p.Id == shortage.MedicationProductId))
            .Select(p => p.InventoryItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (itemIds.Count == 0)
            return new ConceptCover(0m, null, null, StockCoverStatus.Unknown);

        var warehouseIds = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.IsActive
                        && (shortage.PharmacyLocationId == null || l.Id == shortage.PharmacyLocationId)
                        && (filterLocationId == null || l.Id == filterLocationId))
            .Select(l => l.WarehouseId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (warehouseIds.Count == 0)
            return new ConceptCover(0m, null, null, StockCoverStatus.Unknown);

        var rows = await stockGateway.GetStockCoverAsync(itemIds, warehouseIds, cancellationToken);

        var onHand = rows.Sum(r => r.OnHand);
        var daily = rows.Sum(r => r.AverageDailyConsumption);
        var leadTime = rows.Where(r => r.SupplierLeadTimeDays != null).Select(r => r.SupplierLeadTimeDays).Min();
        var cover = StockCoverMath.CoverDays(onHand, daily);

        return new ConceptCover(onHand, cover, leadTime, StockCoverMath.Status(cover, leadTime));
    }
}

// ---- Declaring and resolving --------------------------------------------------------------------

public sealed record DeclareShortageCommand(
    Guid MedicationConceptId,
    ShortageSeverity Severity,
    DateOnly StartDate,
    Guid ReasonItemId,
    Guid? MedicationProductId = null,
    Guid? PharmacyLocationId = null,
    DateOnly? ExpectedResolutionDate = null,
    string? Source = null,
    string? Guidance = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:shortages:manage";

    public string EntityName => "MedicationShortage";

    public string? EntityId => null;
}

public sealed class DeclareShortageCommandValidator : AbstractValidator<DeclareShortageCommand>
{
    public DeclareShortageCommandValidator()
    {
        RuleFor(x => x.MedicationConceptId).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty().WithMessage("A coded shortage reason is required.");
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Source).MaximumLength(300);
        RuleFor(x => x.Guidance).MaximumLength(2000);
    }
}

public sealed class DeclareShortageCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<DeclareShortageCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DeclareShortageCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var conceptValid = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == request.MedicationConceptId && c.IsActive, cancellationToken);

        if (!conceptValid)
            return Result.Failure<Guid>(Error.Validation("MedicationShortage.InvalidMedication", "The medication is not an active catalog entry."));

        var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.Id == request.ReasonItemId && i.IsActive, cancellationToken);

        if (!reasonValid)
            return Result.Failure<Guid>(Error.Validation("MedicationShortage.InvalidReason", "The selected reason is not a valid catalog entry."));

        // Two live shortages for the same medication at the same scope would make "is this short?"
        // depend on which row was read.
        var duplicate = await dbContext.MedicationShortages.AsNoTracking()
            .AnyAsync(
                s => s.EndDate == null
                     && s.MedicationConceptId == request.MedicationConceptId
                     && s.MedicationProductId == request.MedicationProductId
                     && s.PharmacyLocationId == request.PharmacyLocationId,
                cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationShortage.AlreadyDeclared", "A live shortage is already declared for this medication at this scope."));
        }

        try
        {
            var shortage = MedicationShortage.Declare(
                request.MedicationConceptId, request.Severity, request.StartDate, request.ReasonItemId,
                userId, clock.UtcNow, request.MedicationProductId, request.PharmacyLocationId,
                request.ExpectedResolutionDate, request.Source, request.Guidance);

            await unitOfWork.Repository<MedicationShortage>().AddAsync(shortage, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(shortage.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationShortage.InvalidRequest", ex.Message));
        }
    }
}

public sealed record UpdateShortageCommand(
    Guid Id,
    ShortageSeverity Severity,
    Guid ReasonItemId,
    DateOnly? ExpectedResolutionDate,
    string? Source,
    string? Guidance) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:shortages:manage";

    public string EntityName => "MedicationShortage";

    public string? EntityId => Id.ToString();
}

public sealed record ResolveShortageCommand(Guid Id, DateOnly EndDate)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:shortages:manage";

    public string EntityName => "MedicationShortage";

    public string? EntityId => Id.ToString();
}

public sealed class ShortageLifecycleHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<UpdateShortageCommand, Result>,
        IRequestHandler<ResolveShortageCommand, Result>
{
    public async Task<Result> Handle(UpdateShortageCommand request, CancellationToken cancellationToken)
    {
        var shortage = await dbContext.MedicationShortages.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (shortage is null)
            return Result.Failure(Error.NotFound("MedicationShortage.NotFound", "The requested shortage does not exist."));

        var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.Id == request.ReasonItemId && i.IsActive, cancellationToken);

        if (!reasonValid)
            return Result.Failure(Error.Validation("MedicationShortage.InvalidReason", "The selected reason is not a valid catalog entry."));

        try
        {
            shortage.Update(
                request.Severity, request.ReasonItemId, request.ExpectedResolutionDate, request.Source, request.Guidance);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("MedicationShortage.Resolved", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("MedicationShortage.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(ResolveShortageCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var shortage = await dbContext.MedicationShortages.FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (shortage is null)
            return Result.Failure(Error.NotFound("MedicationShortage.NotFound", "The requested shortage does not exist."));

        try
        {
            shortage.Resolve(userId, clock.UtcNow, request.EndDate);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("MedicationShortage.AlreadyResolved", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("MedicationShortage.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
