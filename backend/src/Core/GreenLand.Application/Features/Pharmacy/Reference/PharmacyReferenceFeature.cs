using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Reference;

public sealed record PharmacyLookupItemDto(Guid Id, string Code, string NameEn, string? NameAr);

/// <summary>
/// Server-side autocomplete over the shared clinical catalogs the pharmacy forms select from
/// (dose form, route, dose unit, storage condition, controlled category, LASA group, ingredient).
/// Gated by a pharmacy permission rather than the EMR reference permission so a pharmacist role can
/// be granted catalog lookups without any EMR grant (spec §47) -- the underlying vocabulary stays
/// the one shared with prescribing (spec §7).
/// </summary>
public sealed record SearchPharmacyLookupQuery(string CatalogCode, string? Search, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyLookupItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:reference-data:read";
}

public sealed class SearchPharmacyLookupQueryValidator : AbstractValidator<SearchPharmacyLookupQuery>
{
    public SearchPharmacyLookupQueryValidator()
    {
        RuleFor(x => x.CatalogCode).NotEmpty().MaximumLength(100)
            .Must(PharmacyLookupCatalogs.IsAllowed)
            .WithMessage("That catalog is not available through the pharmacy lookup endpoint.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

/// <summary>
/// The catalogs the pharmacy module is allowed to read through its own permission. An allow-list
/// rather than "any catalog code" so the endpoint cannot be turned into a general reader for
/// vocabularies that belong to other modules' permission boundaries.
/// </summary>
public static class PharmacyLookupCatalogs
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "dose-form",
        "route",
        "dose-unit",
        "frequency",
        "therapeutic-class",
        "storage-condition",
        "controlled-category",
        "lasa-group",
        "pregnancy-category",
        "patient-type",
        "medication-ingredient",
        "specialty",
        "reason-alert-override",
        "reason-cancellation",
        "reason-pharmacy-waste",
        "reason-pharmacy-return",
        "reason-controlled-discrepancy",
        "reason-preparation-rejection",
        "preparation-safety-check",
        "oncology-dose-deviation",
        "reason-medication-shortage",
        "reason-medication-substitution",
        "reason-lot-override",
        "reason-acceptance-rejection",
        "reason-label-reprint",
        "reason-retrospective-dispense",
        "reason-refill-override",
        "reason-counseling-not-given",
        "counseling-topic",
        "antimicrobial-indication",
        "controlled-destruction-method",
        "reason-after-hours-access",
        "reason-break-glass",
        "reason-antimicrobial-stop",
        "identification-type",
        "patient-relationship",
        "reason-non-formulary-request",
        "reason-reconciliation-change",
        "reason-high-alert-override",
        "bsa-formula",
        "nutrition-component-type",
    };

    public static bool IsAllowed(string? catalogCode) =>
        !string.IsNullOrWhiteSpace(catalogCode) && Allowed.Contains(catalogCode);

    public static IReadOnlyCollection<string> All => [.. Allowed.Order()];
}

public sealed class SearchPharmacyLookupQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<SearchPharmacyLookupQuery, Result<IReadOnlyList<PharmacyLookupItemDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyLookupItemDto>>> Handle(
        SearchPharmacyLookupQuery request, CancellationToken cancellationToken)
    {
        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == request.CatalogCode && c.IsActive)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (catalogId is null)
        {
            return Result.Failure<IReadOnlyList<PharmacyLookupItemDto>>(Error.NotFound(
                "PharmacyLookup.UnknownCatalog", $"No active catalog with code '{request.CatalogCode}' exists."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var query = dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId && i.IsActive
                        && (i.EffectiveFrom == null || i.EffectiveFrom <= today)
                        && (i.EffectiveTo == null || i.EffectiveTo >= today));

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.Code.ToLower().Contains(term)
                || i.NameEn.ToLower().Contains(term)
                || (i.NameAr != null && i.NameAr.ToLower().Contains(term))
                || (i.SynonymsCsv != null && i.SynonymsCsv.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(i => i.DisplayOrder).ThenBy(i => i.NameEn)
            .Take(request.Limit)
            .Select(i => new PharmacyLookupItemDto(i.Id, i.Code, i.NameEn, i.NameAr))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyLookupItemDto>>(items);
    }
}

public sealed record PharmacyStaffMemberDto(Guid Id, string Name, string Username);

/// <summary>
/// Users who can act as a witness on a controlled-drug movement or a destruction (spec §22, §28).
/// Deliberately narrow: id and display name only, gated by the permission that actually needs it, so
/// recording a witnessed waste does not require handing pharmacists the user directory.
/// </summary>
public sealed record SearchPharmacyStaffQuery(string? Search, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyStaffMemberDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:returns:record";
}

public sealed class SearchPharmacyStaffQueryValidator : AbstractValidator<SearchPharmacyStaffQuery>
{
    public SearchPharmacyStaffQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchPharmacyStaffQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<SearchPharmacyStaffQuery, Result<IReadOnlyList<PharmacyStaffMemberDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyStaffMemberDto>>> Handle(
        SearchPharmacyStaffQuery request, CancellationToken cancellationToken)
    {
        // The caller can never witness their own action, so they are not offered as a choice.
        var query = dbContext.AppUsers.AsNoTracking()
            .Where(u => u.IsActive && (currentUser.UserId == null || u.Id != currentUser.UserId));

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.Username.ToLower().Contains(term)
                || u.Name.FirstName.ToLower().Contains(term)
                || u.Name.LastName.ToLower().Contains(term));
        }

        var rows = await query
            .OrderBy(u => u.Name.FirstName).ThenBy(u => u.Name.LastName)
            .Take(request.Limit)
            .Select(u => new PharmacyStaffMemberDto(u.Id, u.Name.FirstName + " " + u.Name.LastName, u.Username))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyStaffMemberDto>>(rows);
    }
}

public sealed record PharmacyUnitOfMeasureDto(Guid Id, string Code, string Name, string? NameAr);

public sealed record PharmacyFacilityDto(Guid Id, string Code, string Name, string? NameAr);

/// <summary>
/// Active facilities for the product form's "preferred here" picker (spec §5.2, HIS-071). Served
/// behind a pharmacy permission rather than the HR facility endpoint, for the same reason as the
/// units of measure: the form needs a searchable reference list, not an HR grant.
/// </summary>
public sealed record SearchPharmacyFacilitiesQuery(string? Search, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyFacilityDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class SearchPharmacyFacilitiesQueryValidator : AbstractValidator<SearchPharmacyFacilitiesQuery>
{
    public SearchPharmacyFacilitiesQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}

public sealed class SearchPharmacyFacilitiesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPharmacyFacilitiesQuery, Result<IReadOnlyList<PharmacyFacilityDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyFacilityDto>>> Handle(
        SearchPharmacyFacilitiesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Facilities.AsNoTracking().Where(f => f.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(f =>
                f.Code.ToLower().Contains(term)
                || f.Name.ToLower().Contains(term)
                || (f.ArabicName != null && f.ArabicName.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderBy(f => f.Name)
            .Take(request.Limit)
            .Select(f => new PharmacyFacilityDto(f.Id, f.Code, f.Name, f.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyFacilityDto>>(rows);
    }
}

/// <summary>
/// Inventory units of measure, for the quantities a compounding formula is written in (spec §33).
/// Pharmacy reads them rather than keeping its own list -- an ingredient is consumed from stock, so
/// the unit has to be the one Inventory holds it in.
/// </summary>
public sealed record SearchPharmacyUnitsOfMeasureQuery(string? Search, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyUnitOfMeasureDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:medications:read";
}

public sealed class SearchPharmacyUnitsOfMeasureQueryValidator : AbstractValidator<SearchPharmacyUnitsOfMeasureQuery>
{
    public SearchPharmacyUnitsOfMeasureQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed class SearchPharmacyUnitsOfMeasureQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPharmacyUnitsOfMeasureQuery, Result<IReadOnlyList<PharmacyUnitOfMeasureDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyUnitOfMeasureDto>>> Handle(
        SearchPharmacyUnitsOfMeasureQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.UnitsOfMeasure.AsNoTracking().Where(u => u.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.Code.ToLower().Contains(term)
                || u.Name.ToLower().Contains(term)
                || (u.ArabicName != null && u.ArabicName.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderBy(u => u.Name)
            .Take(request.Limit)
            .Select(u => new PharmacyUnitOfMeasureDto(u.Id, u.Code, u.Name, u.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyUnitOfMeasureDto>>(rows);
    }
}
