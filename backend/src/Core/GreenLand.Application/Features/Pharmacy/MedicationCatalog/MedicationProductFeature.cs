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
    decimal UnitsPerPackage,
    Guid? PackageUnitOfMeasureId,
    string? PackageUnitName,
    Guid? DispensingUnitOfMeasureId,
    string? DispensingUnitName,
    string? Barcode,
    string? GlobalTradeItemNumber,
    string? ManufacturerProductCode,
    bool IsPreferred,
    string? SubstitutionGroupCode,
    string? MarketAuthorizationNumber,
    DateOnly? MarketAuthorizationExpiry,
    bool IsActive);

// ---- Queries ---------------------------------------------------------------------------------

internal static class MedicationProductProjection
{
    internal static IQueryable<MedicationProductDto> Project(IApplicationDbContext dbContext) =>
        from product in dbContext.MedicationProducts.AsNoTracking()
        join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
        join item in dbContext.Items.AsNoTracking() on product.InventoryItemId equals item.Id
        from manufacturer in dbContext.Manufacturers.AsNoTracking()
            .Where(m => m.Id == product.ManufacturerId).DefaultIfEmpty()
        from packageUnit in dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == product.PackageUnitOfMeasureId).DefaultIfEmpty()
        from dispensingUnit in dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => u.Id == product.DispensingUnitOfMeasureId).DefaultIfEmpty()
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
            product.UnitsPerPackage,
            product.PackageUnitOfMeasureId,
            packageUnit != null ? packageUnit.Name : null,
            product.DispensingUnitOfMeasureId,
            dispensingUnit != null ? dispensingUnit.Name : null,
            product.Barcode,
            product.GlobalTradeItemNumber,
            product.ManufacturerProductCode,
            product.IsPreferred,
            product.SubstitutionGroupCode,
            product.MarketAuthorizationNumber,
            product.MarketAuthorizationExpiry,
            product.IsActive);
}

public sealed record ListMedicationProductsQuery(
    Guid? MedicationConceptId = null,
    string? Search = null,
    bool? IsActive = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<MedicationProductDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:products:read";
}

public sealed class ListMedicationProductsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationProductsQuery, Result<IReadOnlyList<MedicationProductDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationProductDto>>> Handle(
        ListMedicationProductsQuery request, CancellationToken cancellationToken)
    {
        var query = MedicationProductProjection.Project(dbContext);

        if (request.MedicationConceptId is { } conceptId)
            query = query.Where(p => p.MedicationConceptId == conceptId);

        if (request.IsActive is { } isActive)
            query = query.Where(p => p.IsActive == isActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Code.ToLower().Contains(term)
                || p.BrandNameEn.ToLower().Contains(term)
                || (p.BrandNameAr != null && p.BrandNameAr.ToLower().Contains(term))
                || (p.Barcode != null && p.Barcode.ToLower().Contains(term))
                || p.MedicationGenericName.ToLower().Contains(term));
        }

        var rows = await query
            .OrderByDescending(p => p.IsPreferred).ThenBy(p => p.BrandNameEn)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .ToListAsync(cancellationToken);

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
        var row = await MedicationProductProjection.Project(dbContext)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        return row is null
            ? Result.Failure<MedicationProductDto>(Error.NotFound(
                "MedicationProduct.NotFound", "The requested product does not exist."))
            : Result.Success(row);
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
    string? SubstitutionGroupCode,
    string? MarketAuthorizationNumber,
    DateOnly? MarketAuthorizationExpiry) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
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
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.GlobalTradeItemNumber).MaximumLength(64);
        // A GTIN that fails its GS1 check digit is a keying error, and the label composer would
        // silently drop AI (01) for it (HIS-053) -- refuse it here, where the person can fix it.
        RuleFor(x => x.GlobalTradeItemNumber)
            .Must(g => Gs1CheckDigit.NormaliseGtin(g) != null)
            .When(x => !string.IsNullOrWhiteSpace(x.GlobalTradeItemNumber))
            .WithMessage("The GTIN must be 8, 12, 13 or 14 digits with a valid GS1 check digit.");
        RuleFor(x => x.ManufacturerProductCode).MaximumLength(64);
        RuleFor(x => x.SubstitutionGroupCode).MaximumLength(64);
        RuleFor(x => x.MarketAuthorizationNumber).MaximumLength(64);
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

        var itemExists = await dbContext.Items.AsNoTracking()
            .AnyAsync(i => i.Id == request.InventoryItemId && i.IsActive, cancellationToken);

        if (!itemExists)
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
                    request.BrandNameEn, request.BrandNameAr, request.InventoryItemId, request.UnitsPerPackage,
                    request.ManufacturerId, request.PackageUnitOfMeasureId, request.DispensingUnitOfMeasureId,
                    request.Barcode, request.GlobalTradeItemNumber, request.ManufacturerProductCode,
                    request.IsPreferred, request.SubstitutionGroupCode, request.MarketAuthorizationNumber,
                    request.MarketAuthorizationExpiry);

                product = existing;
            }
            else
            {
                product = MedicationProduct.Create(
                    request.MedicationConceptId, code, request.BrandNameEn, request.InventoryItemId,
                    request.UnitsPerPackage, request.BrandNameAr, request.ManufacturerId,
                    request.PackageUnitOfMeasureId, request.DispensingUnitOfMeasureId, request.Barcode,
                    request.GlobalTradeItemNumber, request.ManufacturerProductCode, request.IsPreferred,
                    request.SubstitutionGroupCode, request.MarketAuthorizationNumber,
                    request.MarketAuthorizationExpiry);

                await unitOfWork.Repository<MedicationProduct>().AddAsync(product, cancellationToken);
            }

            if (request.IsPreferred)
                await DemoteOtherPreferredAsync(request.MedicationConceptId, product.Id, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(product.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationProduct.InvalidRequest", ex.Message));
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
        {
            other.Update(
                other.BrandNameEn, other.BrandNameAr, other.InventoryItemId, other.UnitsPerPackage,
                other.ManufacturerId, other.PackageUnitOfMeasureId, other.DispensingUnitOfMeasureId,
                other.Barcode, other.GlobalTradeItemNumber, other.ManufacturerProductCode,
                isPreferred: false, other.SubstitutionGroupCode, other.MarketAuthorizationNumber,
                other.MarketAuthorizationExpiry);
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
