using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.MedicationCatalog;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record MedicationProductDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationCode,
    string MedicationGenericName,
    string? MedicationStrength,
    string Code,
    string BrandNameEn,
    string? BrandNameAr,
    Guid? ManufacturerId,
    string? ManufacturerName,
    Guid InventoryItemId,
    string InventoryItemCode,
    string InventoryItemName,
    bool InventoryLotTracked,
    bool InventoryExpiryTracked,
    Guid StockUnitOfMeasureId,
    string StockUnitName,
    decimal UnitsPerPackage,
    Guid? PackageUnitOfMeasureId,
    string? PackageUnitName,
    Guid? DispensingUnitOfMeasureId,
    string? DispensingUnitName,
    Guid? AdministrationUnitOfMeasureId,
    string? AdministrationUnitName,
    decimal? AdministrationUnitsPerDispensingUnit,
    string? Barcode,
    string? GlobalTradeItemNumber,
    string? ManufacturerProductCode,
    bool IsPreferred,
    Guid? SubstitutionGroupId,
    string? SubstitutionGroupCode,
    string? SubstitutionGroupNameEn,
    string? SubstitutionGroupNameAr,
    string? MarketAuthorizationNumber,
    DateOnly? MarketAuthorizationExpiry,
    bool IsActive,
    // The three safety fields (HIS-199). Production has always read them; until now nothing could write
    // them, so every product answered with the default and a screen could not show otherwise.
    bool IsReturnable,
    SubstitutionAcceptability SubstitutionAcceptability,
    SupplyPriority SupplyPriority)
{
    /// <summary>Facilities where this product is the concept's preferred one; attached after the row query, so not a constructor parameter.</summary>
    public IReadOnlyList<Guid> PreferredFacilityIds { get; init; } = [];
}

public sealed record MedicationSubstitutionGroupDto(Guid Id, string Code, string NameEn, string? NameAr, bool IsActive, int ProductCount);

/// <summary>The unit ladder of a product with every factor resolved, for a form to show "20 tablets = 2 boxes = 10,000 mg" before it submits.</summary>
public sealed record MedicationProductUnitsDto(
    Guid MedicationProductId,
    Guid StockUnitOfMeasureId,
    Guid? PackageUnitOfMeasureId,
    Guid? DispensingUnitOfMeasureId,
    Guid? AdministrationUnitOfMeasureId,
    IReadOnlyList<UnitConversionEdge> Conversions);

public sealed record MedicationQuantityConversionDto(
    Guid MedicationProductId,
    decimal Quantity,
    Guid FromUnitOfMeasureId,
    Guid ToUnitOfMeasureId,
    decimal ConvertedQuantity,
    decimal StockQuantity,
    Guid StockUnitOfMeasureId);

// ---- Queries ---------------------------------------------------------------------------------

internal static class MedicationProductProjection
{
    /// <summary>
    /// Everything about a product that is one row's worth; the facility preferences (a list per
    /// product) are attached afterwards by <see cref="WithFacilityPreferencesAsync(IApplicationDbContext, List{MedicationProductDto}, CancellationToken)"/>. Filters go on
    /// <paramref name="products"/>, before the projection: EF cannot see through a positional
    /// record's constructor, so a Where on the DTO after this point does not translate.
    /// </summary>
    internal static IQueryable<MedicationProductDto> Project(IApplicationDbContext dbContext, IQueryable<MedicationProduct> products) =>
        from product in products.AsNoTracking()
        join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
        join item in dbContext.Items.AsNoTracking() on product.InventoryItemId equals item.Id
        join stockUnit in dbContext.UnitsOfMeasure.AsNoTracking() on item.BaseUomId equals stockUnit.Id
        from manufacturer in dbContext.Manufacturers.AsNoTracking()
            .Where(m => m.Id == product.ManufacturerId).DefaultIfEmpty()
        from packageUnit in dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == product.PackageUnitOfMeasureId).DefaultIfEmpty()
        from dispensingUnit in dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == product.DispensingUnitOfMeasureId).DefaultIfEmpty()
        from administrationUnit in dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == product.AdministrationUnitOfMeasureId).DefaultIfEmpty()
        from substitutionGroup in dbContext.MedicationSubstitutionGroups.AsNoTracking()
            .Where(g => g.Id == product.SubstitutionGroupId).DefaultIfEmpty()
        select new MedicationProductDto(
            product.Id,
            product.MedicationConceptId,
            concept.Code,
            concept.GenericNameEn,
            concept.StrengthDisplay,
            product.Code,
            product.BrandNameEn,
            product.BrandNameAr,
            product.ManufacturerId,
            manufacturer != null ? manufacturer.Name : null,
            product.InventoryItemId,
            item.Code,
            item.Name,
            item.LotTrackingRequired,
            item.ExpiryTrackingRequired,
            item.BaseUomId,
            stockUnit.Name,
            product.UnitsPerPackage,
            product.PackageUnitOfMeasureId,
            packageUnit != null ? packageUnit.Name : null,
            product.DispensingUnitOfMeasureId,
            dispensingUnit != null ? dispensingUnit.Name : null,
            product.AdministrationUnitOfMeasureId,
            administrationUnit != null ? administrationUnit.Name : null,
            product.AdministrationUnitsPerDispensingUnit,
            product.Barcode,
            product.GlobalTradeItemNumber,
            product.ManufacturerProductCode,
            product.IsPreferred,
            product.SubstitutionGroupId,
            substitutionGroup != null ? substitutionGroup.Code : null,
            substitutionGroup != null ? substitutionGroup.NameEn : null,
            substitutionGroup != null ? substitutionGroup.NameAr : null,
            product.MarketAuthorizationNumber,
            product.MarketAuthorizationExpiry,
            product.IsActive,
            product.IsReturnable,
            product.SubstitutionAcceptability,
            product.SupplyPriority);

    internal static async Task<List<MedicationProductDto>> WithFacilityPreferencesAsync(
        IApplicationDbContext dbContext, List<MedicationProductDto> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
            return rows;

        var productIds = rows.Select(r => r.Id).ToList();
        var preferences = await dbContext.MedicationProductFacilityPreferences.AsNoTracking()
            .Where(f => productIds.Contains(f.MedicationProductId))
            .Select(f => new { f.MedicationProductId, f.FacilityId })
            .ToListAsync(cancellationToken);

        var byProduct = preferences
            .GroupBy(f => f.MedicationProductId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(f => f.FacilityId).OrderBy(id => id).ToList());

        return rows
            .Select(r => byProduct.TryGetValue(r.Id, out var facilities) ? r with { PreferredFacilityIds = facilities } : r)
            .ToList();
    }

    internal static async Task<MedicationProductDto?> WithFacilityPreferencesAsync(
        IApplicationDbContext dbContext, MedicationProductDto? row, CancellationToken cancellationToken) =>
        row is null ? null : (await WithFacilityPreferencesAsync(dbContext, [row], cancellationToken))[0];
}

public sealed record ListMedicationProductsQuery(
    Guid? MedicationConceptId = null,
    string? Search = null,
    bool? IsActive = null,
    int Limit = 100,
    Guid? SubstitutionGroupId = null) : IQuery<Result<IReadOnlyList<MedicationProductDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class ListMedicationProductsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationProductsQuery, Result<IReadOnlyList<MedicationProductDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationProductDto>>> Handle(
        ListMedicationProductsQuery request, CancellationToken cancellationToken)
    {
        var products = dbContext.MedicationProducts.AsNoTracking();

        if (request.MedicationConceptId is { } conceptId)
            products = products.Where(p => p.MedicationConceptId == conceptId);

        if (request.SubstitutionGroupId is { } groupId)
            products = products.Where(p => p.SubstitutionGroupId == groupId);

        if (request.IsActive is { } isActive)
            products = products.Where(p => p.IsActive == isActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            products = products.Where(p =>
                p.Code.ToLower().Contains(term)
                || p.BrandNameEn.ToLower().Contains(term)
                || (p.BrandNameAr != null && p.BrandNameAr.ToLower().Contains(term))
                || (p.Barcode != null && p.Barcode.ToLower().Contains(term))
                || dbContext.MedicationConcepts.Any(c => c.Id == p.MedicationConceptId && c.GenericNameEn.ToLower().Contains(term)));
        }

        // Ordered and limited on the entity, before the projection: EF cannot translate an OrderBy over the
        // positional DTO (see Project), and doing it there made every product list and search a 500.
        var page = products
            .OrderByDescending(p => p.IsPreferred).ThenBy(p => p.BrandNameEn)
            .Take(Math.Clamp(request.Limit, 1, 500));

        // The joins in Project do not promise to keep the page's order, so it is restored in memory.
        var rows = (await MedicationProductProjection.Project(dbContext, page).ToListAsync(cancellationToken))
            .OrderByDescending(p => p.IsPreferred).ThenBy(p => p.BrandNameEn, StringComparer.Ordinal)
            .ToList();

        rows = await MedicationProductProjection.WithFacilityPreferencesAsync(dbContext, rows, cancellationToken);

        return Result.Success<IReadOnlyList<MedicationProductDto>>(rows);
    }
}

public sealed record GetMedicationProductQuery(Guid Id)
    : IQuery<Result<MedicationProductDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class GetMedicationProductQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMedicationProductQuery, Result<MedicationProductDto>>
{
    public async Task<Result<MedicationProductDto>> Handle(
        GetMedicationProductQuery request, CancellationToken cancellationToken)
    {
        var row = await MedicationProductProjection.WithFacilityPreferencesAsync(
            dbContext,
            await MedicationProductProjection.Project(dbContext, dbContext.MedicationProducts.Where(p => p.Id == request.Id))
                .FirstOrDefaultAsync(cancellationToken),
            cancellationToken);

        return row is null
            ? Result.Failure<MedicationProductDto>(Error.NotFound(
                "MedicationProduct.NotFound", "The requested product does not exist."))
            : Result.Success(row);
    }
}

/// <summary>
/// The product a concept is dispensed as by default (spec §5.2 "preferred product indicator"): the
/// facility's own choice when it has one, else the enterprise default, else nothing -- never an
/// arbitrary active product, because "we had no preference" must stay visible to the pharmacist.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record GetPreferredMedicationProductQuery(Guid MedicationConceptId, Guid? FacilityId = null)
    : IQuery<Result<MedicationProductDto?>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class GetPreferredMedicationProductQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPreferredMedicationProductQuery, Result<MedicationProductDto?>>
{
    public async Task<Result<MedicationProductDto?>> Handle(
        GetPreferredMedicationProductQuery request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId)
        {
            var facilityChoice = await dbContext.MedicationProductFacilityPreferences.AsNoTracking()
                .Where(f => f.MedicationConceptId == request.MedicationConceptId && f.FacilityId == facilityId)
                .Select(f => (Guid?)f.MedicationProductId)
                .FirstOrDefaultAsync(cancellationToken);

            if (facilityChoice is { } productId)
            {
                var chosen = await MedicationProductProjection.Project(
                        dbContext, dbContext.MedicationProducts.Where(p => p.Id == productId && p.IsActive))
                    .FirstOrDefaultAsync(cancellationToken);

                if (chosen is not null)
                    return Result.Success(await MedicationProductProjection.WithFacilityPreferencesAsync(dbContext, chosen, cancellationToken));
            }
        }

        var enterprise = await MedicationProductProjection.Project(
                dbContext,
                dbContext.MedicationProducts.Where(p => p.MedicationConceptId == request.MedicationConceptId && p.IsPreferred && p.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(await MedicationProductProjection.WithFacilityPreferencesAsync(dbContext, enterprise, cancellationToken));
    }
}

public sealed record GetMedicationProductUnitsQuery(Guid MedicationProductId)
    : IQuery<Result<MedicationProductUnitsDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class GetMedicationProductUnitsQueryHandler(IPharmacyUnitConversionService conversions)
    : IRequestHandler<GetMedicationProductUnitsQuery, Result<MedicationProductUnitsDto>>
{
    public async Task<Result<MedicationProductUnitsDto>> Handle(
        GetMedicationProductUnitsQuery request, CancellationToken cancellationToken)
    {
        var profile = await conversions.GetProfileAsync(request.MedicationProductId, cancellationToken);

        if (profile.IsFailure)
            return Result.Failure<MedicationProductUnitsDto>(profile.FirstError);

        var p = profile.Value;

        return Result.Success(new MedicationProductUnitsDto(
            p.MedicationProductId, p.StockUnitOfMeasureId, p.PackageUnitOfMeasureId,
            p.DispensingUnitOfMeasureId, p.AdministrationUnitOfMeasureId, p.Conversions));
    }
}

/// <summary>Server-side conversion for a form: the same arithmetic the dispense will do, so the number the user sees is the number the ledger gets.</summary>
public sealed record ConvertMedicationQuantityQuery(
    Guid MedicationProductId,
    decimal Quantity,
    Guid? FromUnitOfMeasureId = null,
    Guid? ToUnitOfMeasureId = null) : IQuery<Result<MedicationQuantityConversionDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class ConvertMedicationQuantityQueryValidator : AbstractValidator<ConvertMedicationQuantityQuery>
{
    public ConvertMedicationQuantityQueryValidator()
    {
        RuleFor(x => x.MedicationProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class ConvertMedicationQuantityQueryHandler(IPharmacyUnitConversionService conversions)
    : IRequestHandler<ConvertMedicationQuantityQuery, Result<MedicationQuantityConversionDto>>
{
    public async Task<Result<MedicationQuantityConversionDto>> Handle(
        ConvertMedicationQuantityQuery request, CancellationToken cancellationToken)
    {
        var profile = await conversions.GetProfileAsync(request.MedicationProductId, cancellationToken);

        if (profile.IsFailure)
            return Result.Failure<MedicationQuantityConversionDto>(profile.FirstError);

        var from = request.FromUnitOfMeasureId ?? profile.Value.DefaultUnitOfMeasureId;
        var to = request.ToUnitOfMeasureId ?? profile.Value.DefaultUnitOfMeasureId;

        var converted = conversions.Convert(profile.Value, request.Quantity, from, to);
        if (converted.IsFailure)
            return Result.Failure<MedicationQuantityConversionDto>(converted.FirstError);

        var stock = conversions.ToStockUnits(profile.Value, request.Quantity, from);
        if (stock.IsFailure)
            return Result.Failure<MedicationQuantityConversionDto>(stock.FirstError);

        return Result.Success(new MedicationQuantityConversionDto(
            request.MedicationProductId, request.Quantity, from, to,
            converted.Value, stock.Value, profile.Value.StockUnitOfMeasureId));
    }
}

// ---- Create / update -------------------------------------------------------------------------

public sealed record SaveMedicationProductCommand(
    Guid? Id,
    Guid MedicationConceptId,
    string Code,
    string BrandNameEn,
    string? BrandNameAr,
    Guid InventoryItemId,
    decimal UnitsPerPackage,
    Guid? ManufacturerId,
    Guid? PackageUnitOfMeasureId,
    Guid? DispensingUnitOfMeasureId,
    string? Barcode,
    string? GlobalTradeItemNumber,
    string? ManufacturerProductCode,
    bool IsPreferred,
    Guid? SubstitutionGroupId,
    string? MarketAuthorizationNumber,
    DateOnly? MarketAuthorizationExpiry,
    Guid? AdministrationUnitOfMeasureId = null,
    decimal? AdministrationUnitsPerDispensingUnit = null,
    IReadOnlyList<Guid>? PreferredFacilityIds = null,
    // HIS-199. SetReturnable had ZERO callers anywhere -- not production, not tests -- and
    // SetSupplyConstraints had one, in tests/. So all three fields sat at their defaults on every product
    // that has ever existed:
    //
    //   * IsReturnable defaults true and gates HIS-093's per-product return rule, which was therefore
    //     permanently open: no product could ever be declared one the hospital will not restock.
    //   * SubstitutionAcceptability defaults AnyEquivalent and flows onto EVERY replenishment requisition
    //     line -- the wrong answer for a narrow-therapeutic-index product, and precisely what the field
    //     exists to say.
    //   * SupplyPriority defaults Routine. This one is BOUNDED and not overstated: PriorityFor raises it
    //     by shortage severity and by controlled/high-alert status with Math.Max, so escalation always
    //     worked; only the product's own baseline was unsettable.
    //
    // Null means LEAVE AS IS, as elsewhere in this catalogue: this is a full-save command a form posts in
    // its entirety, so a caller that does not yet send these must not reset a product somebody has
    // deliberately marked non-returnable back to returnable.
    bool? IsReturnable = null,
    SubstitutionAcceptability? SubstitutionAcceptability = null,
    SupplyPriority? SupplyPriority = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:products:write";

    public string EntityName => "MedicationProduct";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveMedicationProductCommandValidator : AbstractValidator<SaveMedicationProductCommand>
{
    public SaveMedicationProductCommandValidator()
    {
        RuleFor(x => x.MedicationConceptId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.BrandNameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.BrandNameAr).MaximumLength(300);
        RuleFor(x => x.InventoryItemId).NotEmpty();
        RuleFor(x => x.UnitsPerPackage).GreaterThan(0);
        RuleFor(x => x.AdministrationUnitsPerDispensingUnit).GreaterThan(0)
            .When(x => x.AdministrationUnitsPerDispensingUnit is not null);
        RuleFor(x => x.AdministrationUnitsPerDispensingUnit).NotNull()
            .When(x => x.AdministrationUnitOfMeasureId is not null)
            .WithMessage("An administration unit needs its units-per-dispensing-unit factor.");
        RuleFor(x => x.AdministrationUnitOfMeasureId).NotNull()
            .When(x => x.AdministrationUnitsPerDispensingUnit is not null)
            .WithMessage("A units-per-dispensing-unit factor needs its administration unit.");
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.GlobalTradeItemNumber).MaximumLength(64);
        // A GTIN that fails its GS1 check digit is a keying error, and the label composer would
        // silently drop AI (01) for it (HIS-053) -- refuse it here, where the person can fix it.
        RuleFor(x => x.GlobalTradeItemNumber)
            .Must(g => Gs1CheckDigit.NormaliseGtin(g) != null)
            .When(x => !string.IsNullOrWhiteSpace(x.GlobalTradeItemNumber))
            .WithMessage("The GTIN must be 8, 12, 13 or 14 digits with a valid GS1 check digit.");
        RuleFor(x => x.ManufacturerProductCode).MaximumLength(64);
        RuleFor(x => x.MarketAuthorizationNumber).MaximumLength(64);
        RuleForEach(x => x.PreferredFacilityIds).NotEmpty().When(x => x.PreferredFacilityIds is not null);
        // Enum members, not arbitrary integers: a cast from an out-of-range number would otherwise be
        // stored and then read back as a substitution rule nobody wrote.
        RuleFor(x => x.SubstitutionAcceptability).IsInEnum().When(x => x.SubstitutionAcceptability is not null);
        RuleFor(x => x.SupplyPriority).IsInEnum().When(x => x.SupplyPriority is not null);
    }
}

public sealed class SaveMedicationProductCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveMedicationProductCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveMedicationProductCommand request, CancellationToken cancellationToken)
    {
        var conceptExists = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == request.MedicationConceptId, cancellationToken);

        if (!conceptExists)
        {
            return Result.Failure<Guid>(Error.Validation(
                "MedicationProduct.InvalidConcept", "The selected medication does not exist."));
        }

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.InventoryItemId && i.IsActive)
            .Select(i => new { i.Id, i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "MedicationProduct.InvalidInventoryItem",
                "The selected Inventory item does not exist or is no longer active."));
        }

        // One Inventory item backs one product: two products drawing on the same stock item would
        // make a dispense line's lot traceability ambiguous (spec §10, §24).
        var itemTaken = await dbContext.MedicationProducts.AsNoTracking()
            .AnyAsync(
                p => p.InventoryItemId == request.InventoryItemId && (request.Id == null || p.Id != request.Id),
                cancellationToken);

        if (itemTaken)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationProduct.InventoryItemTaken",
                "That Inventory item is already linked to another pharmaceutical product."));
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var codeTaken = await dbContext.MedicationProducts.AsNoTracking()
            .AnyAsync(p => p.Code == code && (request.Id == null || p.Id != request.Id), cancellationToken);

        if (codeTaken)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationProduct.DuplicateCode", $"A product with code '{code}' already exists."));
        }

        var unitIds = new[] { request.PackageUnitOfMeasureId, request.DispensingUnitOfMeasureId, request.AdministrationUnitOfMeasureId }
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        if (unitIds.Count > 0)
        {
            var knownUnits = await dbContext.UnitsOfMeasure.AsNoTracking()
                .CountAsync(u => unitIds.Contains(u.Id) && u.IsActive, cancellationToken);

            if (knownUnits != unitIds.Count)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "MedicationProduct.InvalidUnit", "One of the selected units of measure does not exist or is inactive."));
            }
        }

        if (request.SubstitutionGroupId is { } groupId)
        {
            var groupExists = await dbContext.MedicationSubstitutionGroups.AsNoTracking()
                .AnyAsync(g => g.Id == groupId && g.IsActive, cancellationToken);

            if (!groupExists)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "MedicationProduct.InvalidSubstitutionGroup", "The selected substitution group does not exist or is retired."));
            }
        }

        var facilityIds = (request.PreferredFacilityIds ?? []).Distinct().ToList();

        if (facilityIds.Count > 0)
        {
            var knownFacilities = await dbContext.Facilities.AsNoTracking()
                .CountAsync(f => facilityIds.Contains(f.Id), cancellationToken);

            if (knownFacilities != facilityIds.Count)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "MedicationProduct.InvalidFacility", "One of the selected facilities does not exist."));
            }
        }

        // The pack-to-dispensing factor has one source. When the Inventory item already defines the
        // conversion between the two units the product names, that factor is adopted here rather
        // than letting the product carry a second, possibly different, number (spec §5.2, §8).
        var unitsPerPackage = request.UnitsPerPackage;

        if (request.PackageUnitOfMeasureId is { } packageUom && request.DispensingUnitOfMeasureId is { } dispensingUom && packageUom != dispensingUom)
        {
            var itemFactor = await dbContext.ItemUnitConversions.AsNoTracking()
                .Where(c => c.ItemId == request.InventoryItemId && c.IsActive)
                .Where(c => (c.FromUomId == packageUom && c.ToUomId == dispensingUom) || (c.FromUomId == dispensingUom && c.ToUomId == packageUom))
                .OrderByDescending(c => c.EffectiveDate)
                .Select(c => new { c.FromUomId, c.Factor })
                .FirstOrDefaultAsync(cancellationToken);

            if (itemFactor is not null)
                unitsPerPackage = itemFactor.FromUomId == packageUom ? itemFactor.Factor : 1m / itemFactor.Factor;
        }

        try
        {
            MedicationProduct product;

            if (request.Id is { } id)
            {
                var existing = await dbContext.MedicationProducts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "MedicationProduct.NotFound", "The requested product does not exist."));
                }

                existing.Update(
                    request.BrandNameEn, request.BrandNameAr, request.InventoryItemId, unitsPerPackage,
                    request.ManufacturerId, request.PackageUnitOfMeasureId, request.DispensingUnitOfMeasureId,
                    request.Barcode, request.GlobalTradeItemNumber, request.ManufacturerProductCode,
                    request.IsPreferred, request.SubstitutionGroupId, request.MarketAuthorizationNumber,
                    request.MarketAuthorizationExpiry, request.AdministrationUnitOfMeasureId,
                    request.AdministrationUnitsPerDispensingUnit);

                product = existing;
            }
            else
            {
                product = MedicationProduct.Create(
                    request.MedicationConceptId, code, request.BrandNameEn, request.InventoryItemId,
                    unitsPerPackage, request.BrandNameAr, request.ManufacturerId,
                    request.PackageUnitOfMeasureId, request.DispensingUnitOfMeasureId, request.Barcode,
                    request.GlobalTradeItemNumber, request.ManufacturerProductCode, request.IsPreferred,
                    request.SubstitutionGroupId, request.MarketAuthorizationNumber,
                    request.MarketAuthorizationExpiry, request.AdministrationUnitOfMeasureId,
                    request.AdministrationUnitsPerDispensingUnit);

                await unitOfWork.Repository<MedicationProduct>().AddAsync(product, cancellationToken);
            }

            ApplySafetyFields(product, request);

            if (request.IsPreferred)
                await DemoteOtherPreferredAsync(request.MedicationConceptId, product.Id, cancellationToken);

            await SyncFacilityPreferencesAsync(product, facilityIds, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(product.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationProduct.InvalidRequest", ex.Message));
        }
    }

    /// <summary>
    /// The two HIS-093/HIS-076 setters, called the way <c>SetPreferred</c> already is a few lines below
    /// (HIS-199). Each field is applied only when the caller supplied it, so a save that does not mention
    /// them leaves the product as it was.
    ///
    /// <para>
    /// <c>SetSupplyConstraints</c> takes both of its fields together, so the one the caller did not supply
    /// is carried through from the product rather than defaulted -- otherwise renaming a product would
    /// reset its substitution rule to <c>AnyEquivalent</c>.
    /// </para>
    /// </summary>
    private static void ApplySafetyFields(MedicationProduct product, SaveMedicationProductCommand request)
    {
        if (request.IsReturnable is { } isReturnable)
            product.SetReturnable(isReturnable);

        if (request.SubstitutionAcceptability is not null || request.SupplyPriority is not null)
        {
            product.SetSupplyConstraints(
                request.SubstitutionAcceptability ?? product.SubstitutionAcceptability,
                request.SupplyPriority ?? product.SupplyPriority);
        }
    }

    /// <summary>
    /// "Preferred" answers "which product do we reach for by default", so exactly one product per
    /// concept may hold it. Marking a new one demotes the incumbent rather than silently creating
    /// two defaults.
    /// </summary>
    private async Task DemoteOtherPreferredAsync(Guid conceptId, Guid keepProductId, CancellationToken cancellationToken)
    {
        var others = await dbContext.MedicationProducts
            .Where(p => p.MedicationConceptId == conceptId && p.IsPreferred && p.Id != keepProductId)
            .ToListAsync(cancellationToken);

        foreach (var other in others)
            other.SetPreferred(false);
    }

    /// <summary>
    /// The facilities listed are the ones where this product is the concept's choice: a row per
    /// facility is created or re-pointed at this product (taking the slot from whichever product
    /// held it), and rows for facilities no longer listed are removed.
    /// </summary>
    private async Task SyncFacilityPreferencesAsync(MedicationProduct product, List<Guid> facilityIds, CancellationToken cancellationToken)
    {
        var conceptRows = await dbContext.MedicationProductFacilityPreferences
            .Where(f => f.MedicationConceptId == product.MedicationConceptId)
            .ToListAsync(cancellationToken);

        foreach (var row in conceptRows.Where(r => r.MedicationProductId == product.Id && !facilityIds.Contains(r.FacilityId)))
            dbContext.MedicationProductFacilityPreferences.Remove(row);

        foreach (var facilityId in facilityIds)
        {
            var row = conceptRows.FirstOrDefault(r => r.FacilityId == facilityId);

            if (row is null)
            {
                dbContext.MedicationProductFacilityPreferences.Add(
                    MedicationProductFacilityPreference.Create(product.MedicationConceptId, facilityId, product.Id));
            }
            else if (row.MedicationProductId != product.Id)
            {
                row.Prefer(product.Id);
            }
        }
    }
}

// ---- Activation ------------------------------------------------------------------------------

public sealed record SetMedicationProductActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:products:write";

    public string EntityName => "MedicationProduct";

    public string? EntityId => Id.ToString();
}

public sealed class SetMedicationProductActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetMedicationProductActiveCommand, Result>
{
    public async Task<Result> Handle(SetMedicationProductActiveCommand request, CancellationToken cancellationToken)
    {
        var product = await dbContext.MedicationProducts.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (product is null)
            return Result.Failure(Error.NotFound("MedicationProduct.NotFound", "The requested product does not exist."));

        if (request.IsActive)
            product.Activate();
        else
            product.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Substitution groups ---------------------------------------------------------------------

/// <summary>Reference list for the product form's group picker (spec §5.2, §7): searched server-side, never loaded whole.</summary>
public sealed record ListMedicationSubstitutionGroupsQuery(string? Search = null, bool IncludeInactive = false, int Limit = 20)
    : IQuery<Result<IReadOnlyList<MedicationSubstitutionGroupDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class ListMedicationSubstitutionGroupsQueryValidator : AbstractValidator<ListMedicationSubstitutionGroupsQuery>
{
    public ListMedicationSubstitutionGroupsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}

public sealed class ListMedicationSubstitutionGroupsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationSubstitutionGroupsQuery, Result<IReadOnlyList<MedicationSubstitutionGroupDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationSubstitutionGroupDto>>> Handle(
        ListMedicationSubstitutionGroupsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationSubstitutionGroups.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(g => g.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(g =>
                g.Code.ToLower().Contains(term)
                || g.NameEn.ToLower().Contains(term)
                || (g.NameAr != null && g.NameAr.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderBy(g => g.NameEn)
            .Take(request.Limit)
            .Select(g => new MedicationSubstitutionGroupDto(
                g.Id, g.Code, g.NameEn, g.NameAr, g.IsActive,
                dbContext.MedicationProducts.Count(p => p.SubstitutionGroupId == g.Id)))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<MedicationSubstitutionGroupDto>>(rows);
    }
}

public sealed record SaveMedicationSubstitutionGroupCommand(Guid? Id, string Code, string NameEn, string? NameAr, bool IsActive = true)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:products:write";

    public string EntityName => "MedicationSubstitutionGroup";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveMedicationSubstitutionGroupCommandValidator : AbstractValidator<SaveMedicationSubstitutionGroupCommand>
{
    public SaveMedicationSubstitutionGroupCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
    }
}

public sealed class SaveMedicationSubstitutionGroupCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveMedicationSubstitutionGroupCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveMedicationSubstitutionGroupCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var codeTaken = await dbContext.MedicationSubstitutionGroups.AsNoTracking()
            .AnyAsync(g => g.Code == code && (request.Id == null || g.Id != request.Id), cancellationToken);

        if (codeTaken)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationSubstitutionGroup.DuplicateCode", $"A substitution group with code '{code}' already exists."));
        }

        try
        {
            MedicationSubstitutionGroup group;

            if (request.Id is { } id)
            {
                var existing = await dbContext.MedicationSubstitutionGroups.FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "MedicationSubstitutionGroup.NotFound", "The requested substitution group does not exist."));
                }

                existing.Rename(request.NameEn, request.NameAr);
                group = existing;
            }
            else
            {
                group = MedicationSubstitutionGroup.Create(code, request.NameEn, request.NameAr);
                await unitOfWork.Repository<MedicationSubstitutionGroup>().AddAsync(group, cancellationToken);
            }

            if (request.IsActive)
                group.Activate();
            else
                group.Deactivate();

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(group.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationSubstitutionGroup.InvalidRequest", ex.Message));
        }
    }
}
