using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Compounding;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record NutritionComponentProfileDto(
    Guid Id,
    Guid NutritionComponentItemId,
    string ComponentName,
    Guid UnitItemId,
    string UnitName,
    decimal? KilocaloriesPerUnit,
    decimal? MilliosmolesPerUnit,
    decimal? MillilitresPerUnit,
    NutritionComponentRole Role,
    decimal? PrecipitationFactorPerUnit,
    string? Reference,
    bool IsActive);

public sealed record NutritionComponentDto(
    Guid Id,
    Guid NutritionComponentItemId,
    string ComponentName,
    Guid? MedicationProductId,
    string? ProductBrandName,
    decimal Amount,
    Guid UnitItemId,
    string UnitName,
    int DisplayOrder,
    string? Notes,
    bool HasProfile);

/// <summary>
/// What the governed configuration says this bag adds up to (spec §36). Every value is nullable, and
/// <see cref="UnconfiguredComponents"/> names the components that stopped it being computed -- the
/// system reports what it cannot calculate instead of quietly filling a number in.
/// </summary>
public sealed record NutritionCalculationDto(
    decimal? TotalVolumeMl,
    decimal? TotalKilocalories,
    decimal? TotalMilliosmoles,
    decimal? OsmolarityMOsmPerL,
    IReadOnlyList<string> UnconfiguredComponents);

// ---- The calculation ---------------------------------------------------------------------------

/// <summary>
/// Adds up a nutrition order from the configured component profiles (spec §36: "provide calculation
/// support only from clinically governed formulas/configuration").
///
/// The arithmetic here is deliberately dumb -- multiply an amount by a configured factor and sum. No
/// clinical formula lives in this code. If a component has no active profile for the unit it was
/// ordered in, the total it feeds is left null and the component is named, because a total that
/// silently omits a component would read as complete.
/// </summary>
internal static class NutritionCalculator
{
    internal static async Task<NutritionCalculationDto> CalculateAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var components = await dbContext.NutritionOrderComponents.AsNoTracking()
            .Where(c => c.CompoundingOrderId == compoundingOrderId)
            .Select(c => new
            {
                c.NutritionComponentItemId,
                c.UnitItemId,
                c.Amount,
                Name = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.NutritionComponentItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        if (components.Count == 0)
            return new NutritionCalculationDto(null, null, null, null, []);

        var componentIds = components.Select(c => c.NutritionComponentItemId).Distinct().ToList();

        var profiles = await dbContext.NutritionComponentProfiles.AsNoTracking()
            .Where(p => p.IsActive && componentIds.Contains(p.NutritionComponentItemId))
            .ToListAsync(cancellationToken);

        decimal? totalVolume = null;
        decimal? totalKilocalories = null;
        decimal? totalMilliosmoles = null;
        var unconfigured = new List<string>();

        foreach (var component in components)
        {
            var profile = profiles.FirstOrDefault(p =>
                p.NutritionComponentItemId == component.NutritionComponentItemId && p.UnitItemId == component.UnitItemId);

            if (profile is null)
            {
                unconfigured.Add(component.Name ?? string.Empty);
                continue;
            }

            if (profile.MillilitresPerUnit is { } mlPerUnit)
                totalVolume = (totalVolume ?? 0m) + (component.Amount * mlPerUnit);

            if (profile.KilocaloriesPerUnit is { } kcalPerUnit)
                totalKilocalories = (totalKilocalories ?? 0m) + (component.Amount * kcalPerUnit);

            if (profile.MilliosmolesPerUnit is { } mosmPerUnit)
                totalMilliosmoles = (totalMilliosmoles ?? 0m) + (component.Amount * mosmPerUnit);
        }

        // Osmolarity is milliosmoles per litre, so it needs both halves and a volume that is not zero.
        var osmolarity = totalMilliosmoles is { } mosm && totalVolume is > 0
            ? mosm / (totalVolume.Value / 1000m)
            : (decimal?)null;

        // A partial total is worse than none: it looks like the whole bag. Anything unconfigured
        // suppresses every figure and the caller is told which components are missing a profile.
        if (unconfigured.Count > 0)
            return new NutritionCalculationDto(null, null, null, null, unconfigured);

        return new NutritionCalculationDto(
            totalVolume,
            totalKilocalories is null ? null : decimal.Round(totalKilocalories.Value, 3),
            totalMilliosmoles is null ? null : decimal.Round(totalMilliosmoles.Value, 3),
            osmolarity is null ? null : decimal.Round(osmolarity.Value, 3),
            []);
    }
}

// ---- Order components --------------------------------------------------------------------------

public sealed record GetNutritionOrderQuery(Guid CompoundingOrderId)
    : IQuery<Result<NutritionOrderDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed record NutritionOrderDto(
    Guid CompoundingOrderId,
    IReadOnlyList<NutritionComponentDto> Components,
    NutritionCalculationDto Calculation);

public sealed class GetNutritionOrderQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetNutritionOrderQuery, Result<NutritionOrderDto>>
{
    public async Task<Result<NutritionOrderDto>> Handle(
        GetNutritionOrderQuery request, CancellationToken cancellationToken)
    {
        var components = await dbContext.NutritionOrderComponents.AsNoTracking()
            .Where(c => c.CompoundingOrderId == request.CompoundingOrderId)
            .Select(c => new
            {
                Component = c,
                ComponentName = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.NutritionComponentItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
                UnitName = dbContext.ClinicalCatalogItems.Where(i => i.Id == c.UnitItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == c.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
                HasProfile = dbContext.NutritionComponentProfiles
                    .Any(p => p.IsActive
                              && p.NutritionComponentItemId == c.NutritionComponentItemId
                              && p.UnitItemId == c.UnitItemId),
            })
            .ToListAsync(cancellationToken);

        var calculation = await NutritionCalculator.CalculateAsync(dbContext, request.CompoundingOrderId, cancellationToken);

        var rows = components
            .OrderBy(c => c.Component.DisplayOrder)
            .Select(c => new NutritionComponentDto(
                c.Component.Id,
                c.Component.NutritionComponentItemId,
                c.ComponentName ?? string.Empty,
                c.Component.MedicationProductId,
                c.ProductName,
                c.Component.Amount,
                c.Component.UnitItemId,
                c.UnitName ?? string.Empty,
                c.Component.DisplayOrder,
                c.Component.Notes,
                c.HasProfile))
            .ToList();

        return Result.Success(new NutritionOrderDto(request.CompoundingOrderId, rows, calculation));
    }
}

public sealed record NutritionComponentInput(
    Guid NutritionComponentItemId,
    decimal Amount,
    Guid UnitItemId,
    Guid? MedicationProductId = null,
    int DisplayOrder = 0,
    string? Notes = null);

/// <summary>
/// Sets the structured components of a patient-specific nutrition order (spec §36). Replaces the set
/// as a whole, because a bag is one prescription rather than a running list of edits.
/// </summary>
public sealed record SaveNutritionComponentsCommand(
    Guid CompoundingOrderId,
    IReadOnlyList<NutritionComponentInput> Components)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "NutritionOrderComponent";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class SaveNutritionComponentsCommandValidator : AbstractValidator<SaveNutritionComponentsCommand>
{
    public SaveNutritionComponentsCommandValidator()
    {
        RuleFor(x => x.CompoundingOrderId).NotEmpty();
        RuleFor(x => x.Components).NotEmpty().WithMessage("A nutrition order needs at least one component.");
        RuleForEach(x => x.Components).ChildRules(component =>
        {
            component.RuleFor(c => c.NutritionComponentItemId).NotEmpty();
            component.RuleFor(c => c.UnitItemId).NotEmpty();
            component.RuleFor(c => c.Amount).GreaterThan(0);
            component.RuleFor(c => c.Notes).MaximumLength(1000);
        });
    }
}

public sealed class SaveNutritionComponentsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveNutritionComponentsCommand, Result>
{
    public async Task<Result> Handle(SaveNutritionComponentsCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.CompoundingOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.CompoundingOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("CompoundingOrder.NotFound", "The requested compounding order does not exist."));

        if (order.Status is not CompoundingOrderStatus.Requested)
        {
            return Result.Failure(Error.Conflict(
                "NutritionOrderComponent.OrderNotOpen",
                $"A compounding order in status '{order.Status}' can no longer have its components changed."));
        }

        var catalogIds = request.Components.Select(c => c.NutritionComponentItemId)
            .Concat(request.Components.Select(c => c.UnitItemId))
            .Distinct().ToList();

        var validCatalogItems = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .CountAsync(i => catalogIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (validCatalogItems != catalogIds.Count)
        {
            return Result.Failure(Error.Validation(
                "NutritionOrderComponent.InvalidReference", "One or more component types or units are not active catalog entries."));
        }

        // Replaced delete-then-insert with a save between, the same shape the formula ingredients use:
        // soft delete turns a removal into an update, so old and new rows would collide in one batch.
        var existing = await dbContext.NutritionOrderComponents
            .Where(c => c.CompoundingOrderId == request.CompoundingOrderId)
            .ToListAsync(cancellationToken);

        dbContext.NutritionOrderComponents.RemoveRange(existing);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            foreach (var input in request.Components)
            {
                dbContext.NutritionOrderComponents.Add(NutritionOrderComponent.Create(
                    request.CompoundingOrderId, input.NutritionComponentItemId, input.Amount, input.UnitItemId,
                    input.MedicationProductId, input.DisplayOrder, input.Notes));
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("NutritionOrderComponent.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Governed configuration --------------------------------------------------------------------

public sealed record ListNutritionProfilesQuery(bool? IsActive = null)
    : IQuery<Result<IReadOnlyList<NutritionComponentProfileDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class ListNutritionProfilesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListNutritionProfilesQuery, Result<IReadOnlyList<NutritionComponentProfileDto>>>
{
    public async Task<Result<IReadOnlyList<NutritionComponentProfileDto>>> Handle(
        ListNutritionProfilesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.NutritionComponentProfiles.AsNoTracking();

        if (request.IsActive is { } isActive)
            query = query.Where(p => p.IsActive == isActive);

        var rows = await query
            .Select(p => new NutritionComponentProfileDto(
                p.Id,
                p.NutritionComponentItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == p.NutritionComponentItemId)
                    .Select(i => i.NameEn).FirstOrDefault() ?? string.Empty,
                p.UnitItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == p.UnitItemId)
                    .Select(i => i.NameEn).FirstOrDefault() ?? string.Empty,
                p.KilocaloriesPerUnit,
                p.MilliosmolesPerUnit,
                p.MillilitresPerUnit,
                p.Role,
                p.PrecipitationFactorPerUnit,
                p.Reference,
                p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<NutritionComponentProfileDto>>(
            rows.OrderBy(p => p.ComponentName).ThenBy(p => p.UnitName).ToList());
    }
}

/// <summary>
/// Creates or edits one governed nutrition factor (spec §36). Gated by the same permission that
/// publishes a formula version: these numbers decide what a TPN bag is calculated to contain, so they
/// are governance, not day-to-day data entry.
/// </summary>
public sealed record SaveNutritionProfileCommand(
    Guid? Id,
    Guid NutritionComponentItemId,
    Guid UnitItemId,
    decimal? KilocaloriesPerUnit,
    decimal? MilliosmolesPerUnit,
    decimal? MillilitresPerUnit,
    string? Reference,
    NutritionComponentRole Role = NutritionComponentRole.Other,
    decimal? PrecipitationFactorPerUnit = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "NutritionComponentProfile";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveNutritionProfileCommandValidator : AbstractValidator<SaveNutritionProfileCommand>
{
    public SaveNutritionProfileCommandValidator()
    {
        RuleFor(x => x.NutritionComponentItemId).NotEmpty();
        RuleFor(x => x.UnitItemId).NotEmpty();
        RuleFor(x => x.Reference).MaximumLength(500);
    }
}

public sealed class SaveNutritionProfileCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveNutritionProfileCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveNutritionProfileCommand request, CancellationToken cancellationToken)
    {
        var catalogIds = new[] { request.NutritionComponentItemId, request.UnitItemId };

        var validCatalogItems = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .CountAsync(i => catalogIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (validCatalogItems != catalogIds.Length)
        {
            return Result.Failure<Guid>(Error.Validation(
                "NutritionComponentProfile.InvalidReference", "The component type or unit is not an active catalog entry."));
        }

        var duplicate = await dbContext.NutritionComponentProfiles.AsNoTracking()
            .AnyAsync(
                p => p.NutritionComponentItemId == request.NutritionComponentItemId
                     && p.UnitItemId == request.UnitItemId
                     && (request.Id == null || p.Id != request.Id),
                cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "NutritionComponentProfile.Duplicate", "This component already has a profile for that unit."));
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.NutritionComponentProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "NutritionComponentProfile.NotFound", "The requested profile does not exist."));
                }

                existing.Update(
                    request.KilocaloriesPerUnit, request.MilliosmolesPerUnit, request.MillilitresPerUnit, request.Reference,
                    request.Role, request.PrecipitationFactorPerUnit);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var profile = NutritionComponentProfile.Create(
                request.NutritionComponentItemId, request.UnitItemId, request.KilocaloriesPerUnit,
                request.MilliosmolesPerUnit, request.MillilitresPerUnit, request.Reference,
                request.Role, request.PrecipitationFactorPerUnit);

            await unitOfWork.Repository<NutritionComponentProfile>().AddAsync(profile, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(profile.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("NutritionComponentProfile.InvalidRequest", ex.Message));
        }
    }
}

public sealed record SetNutritionProfileActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "NutritionComponentProfile";

    public string? EntityId => Id.ToString();
}

public sealed class SetNutritionProfileActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetNutritionProfileActiveCommand, Result>
{
    public async Task<Result> Handle(SetNutritionProfileActiveCommand request, CancellationToken cancellationToken)
    {
        var profile = await dbContext.NutritionComponentProfiles.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (profile is null)
            return Result.Failure(Error.NotFound("NutritionComponentProfile.NotFound", "The requested profile does not exist."));

        if (request.IsActive)
            profile.Activate();
        else
            profile.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
