using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Compounding;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record NutritionSafetyLimitDto(
    Guid Id,
    NutritionSafetyLimitType LimitType,
    NutritionAccessRoute? AccessRoute,
    decimal MaximumValue,
    string? Reference,
    bool IsActive);

/// <summary>Why a limit could not be applied, or <see cref="None"/> when it was.</summary>
public enum NutritionLimitOutcome
{
    /// <summary>The value was computed and sits inside the configured ceiling.</summary>
    WithinLimit = 1,

    Breached = 2,

    /// <summary>No limit is configured for this bag. Nothing is invented; the check simply does not apply.</summary>
    NotConfigured = 3,

    /// <summary>
    /// A limit exists and the value it needs could not be computed — an unconfigured component, a
    /// missing access route, or a calcium or phosphate component whose precipitation factor nobody
    /// has set. Reported, never silently passed.
    /// </summary>
    CannotEvaluate = 4,
}

/// <summary>One hard limit's verdict on one bag (spec §36).</summary>
public sealed record NutritionLimitCheckDto(
    NutritionSafetyLimitType LimitType,
    NutritionAccessRoute? AccessRoute,
    NutritionLimitOutcome Outcome,
    decimal? Value,
    decimal? MaximumValue,
    string? Reference,
    string Message);

/// <summary>
/// What the governed limits make of an admixture (spec §36).
///
/// <para>
/// <see cref="Breaches"/> is what refuses a preparation. <see cref="Unevaluable"/> is deliberately
/// separate and deliberately does not refuse: "the room could not tell" is a different statement from
/// "this bag is unsafe", and a system that blocked every bag it could not fully evaluate would be
/// switched off within a week.
/// </para>
/// </summary>
public sealed record NutritionSafetyDto(IReadOnlyList<NutritionLimitCheckDto> Checks)
{
    public IReadOnlyList<NutritionLimitCheckDto> Breaches =>
        Checks.Where(c => c.Outcome is NutritionLimitOutcome.Breached).ToList();

    public IReadOnlyList<NutritionLimitCheckDto> Unevaluable =>
        Checks.Where(c => c.Outcome is NutritionLimitOutcome.CannotEvaluate).ToList();

    public bool IsSafe => Breaches.Count == 0;
}

// ---- The evaluator -------------------------------------------------------------------------------

/// <summary>
/// Judges a nutrition order against the configured hard limits (spec §36). One service, so the
/// worksheet's preview and the refusal that stops a bag being made cannot disagree.
/// </summary>
public interface INutritionSafetyEvaluator
{
    Task<NutritionSafetyDto> EvaluateAsync(Guid compoundingOrderId, CancellationToken cancellationToken);
}

public sealed class NutritionSafetyEvaluator(IApplicationDbContext dbContext) : INutritionSafetyEvaluator
{
    public async Task<NutritionSafetyDto> EvaluateAsync(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var limits = await dbContext.NutritionSafetyLimits.AsNoTracking()
            .Where(l => l.IsActive)
            .ToListAsync(cancellationToken);

        if (limits.Count == 0)
            return new NutritionSafetyDto([]);

        var order = await dbContext.CompoundingOrders.AsNoTracking()
            .Where(o => o.Id == compoundingOrderId)
            .Select(o => new { o.NutritionAccessRoute })
            .FirstOrDefaultAsync(cancellationToken);

        var route = order?.NutritionAccessRoute;

        var calculation = await NutritionCalculator.CalculateAsync(dbContext, compoundingOrderId, cancellationToken);
        var precipitation = await CalciumPhosphateProductAsync(dbContext, compoundingOrderId, calculation.TotalVolumeMl, cancellationToken);

        var checks = new List<NutritionLimitCheckDto>();

        foreach (var limit in limits.Where(l => l.AppliesTo(route)))
        {
            switch (limit.LimitType)
            {
                case NutritionSafetyLimitType.Osmolarity:
                    checks.Add(Osmolarity(limit, route, calculation));
                    break;

                case NutritionSafetyLimitType.CalciumPhosphateProduct:
                    checks.Add(Precipitation(limit, precipitation));
                    break;
            }
        }

        // An osmolarity ceiling exists for each route, and a bag with no route recorded is governed by
        // neither. Saying so once beats saying nothing at all.
        if (route is null && limits.Exists(l => l.LimitType is NutritionSafetyLimitType.Osmolarity))
        {
            checks.Add(new NutritionLimitCheckDto(
                NutritionSafetyLimitType.Osmolarity,
                null,
                NutritionLimitOutcome.CannotEvaluate,
                calculation.OsmolarityMOsmPerL,
                null,
                null,
                "No access route is recorded for this bag, so neither osmolarity ceiling applies to it."));
        }

        return new NutritionSafetyDto(checks);
    }

    private static NutritionLimitCheckDto Osmolarity(
        NutritionSafetyLimit limit, NutritionAccessRoute? route, NutritionCalculationDto calculation)
    {
        if (calculation.OsmolarityMOsmPerL is not { } osmolarity)
        {
            return new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.CannotEvaluate, null,
                limit.MaximumValue, limit.Reference,
                calculation.UnconfiguredComponents.Count > 0
                    ? $"Osmolarity could not be computed: {string.Join(", ", calculation.UnconfiguredComponents)} have no governed profile."
                    : "Osmolarity could not be computed from this order's components.");
        }

        return limit.IsBreachedBy(osmolarity)
            ? new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.Breached, osmolarity,
                limit.MaximumValue, limit.Reference,
                $"Osmolarity {osmolarity:0.##} mOsm/L exceeds the {limit.MaximumValue:0.##} mOsm/L ceiling for a {route?.ToString()?.ToLowerInvariant() ?? "unspecified"} line.")
            : new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.WithinLimit, osmolarity,
                limit.MaximumValue, limit.Reference,
                $"Osmolarity {osmolarity:0.##} mOsm/L is within the {limit.MaximumValue:0.##} mOsm/L ceiling.");
    }

    private static NutritionLimitCheckDto Precipitation(NutritionSafetyLimit limit, PrecipitationResult precipitation)
    {
        if (precipitation.Product is not { } product)
        {
            return new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.CannotEvaluate, null,
                limit.MaximumValue, limit.Reference, precipitation.Explanation);
        }

        return limit.IsBreachedBy(product)
            ? new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.Breached, product,
                limit.MaximumValue, limit.Reference,
                $"Calcium-phosphate product {product:0.##} exceeds the configured ceiling of {limit.MaximumValue:0.##}; this admixture is at risk of precipitating.")
            : new NutritionLimitCheckDto(
                limit.LimitType, limit.AccessRoute, NutritionLimitOutcome.WithinLimit, product,
                limit.MaximumValue, limit.Reference,
                $"Calcium-phosphate product {product:0.##} is within the configured ceiling of {limit.MaximumValue:0.##}.");
    }

    internal sealed record PrecipitationResult(decimal? Product, string Explanation);

    /// <summary>
    /// Calcium in mEq/L multiplied by phosphate in mmol/L, from the governed per-unit factors.
    ///
    /// <para>
    /// A bag with neither is not at risk and is not checked. A bag with one of them is not at risk
    /// either — it takes both to precipitate — so that reads as within limit rather than unevaluable.
    /// What is unevaluable is a bag with both whose factors or volume are missing.
    /// </para>
    /// </summary>
    internal static async Task<PrecipitationResult> CalciumPhosphateProductAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, decimal? totalVolumeMl, CancellationToken cancellationToken)
    {
        var components = await dbContext.NutritionOrderComponents.AsNoTracking()
            .Where(c => c.CompoundingOrderId == compoundingOrderId)
            .Select(c => new { c.NutritionComponentItemId, c.UnitItemId, c.Amount })
            .ToListAsync(cancellationToken);

        if (components.Count == 0)
            return new PrecipitationResult(0m, "No components.");

        var componentIds = components.Select(c => c.NutritionComponentItemId).Distinct().ToList();

        var profiles = await dbContext.NutritionComponentProfiles.AsNoTracking()
            .Where(p => p.IsActive && componentIds.Contains(p.NutritionComponentItemId))
            .Where(p => p.Role != NutritionComponentRole.Other)
            .ToListAsync(cancellationToken);

        if (profiles.Count == 0)
            return new PrecipitationResult(0m, "This bag contains neither a governed calcium nor a governed phosphate component.");

        decimal? calcium = null;
        decimal? phosphate = null;
        var missing = new List<string>();

        foreach (var component in components)
        {
            var profile = profiles.FirstOrDefault(p =>
                p.NutritionComponentItemId == component.NutritionComponentItemId && p.UnitItemId == component.UnitItemId);

            if (profile is null)
                continue;

            if (profile.PrecipitationFactorPerUnit is not { } factor)
            {
                missing.Add(profile.Role.ToString());
                continue;
            }

            var contribution = component.Amount * factor;

            if (profile.Role is NutritionComponentRole.Calcium)
                calcium = (calcium ?? 0m) + contribution;
            else
                phosphate = (phosphate ?? 0m) + contribution;
        }

        if (missing.Count > 0)
        {
            return new PrecipitationResult(
                null,
                $"The calcium-phosphate product could not be computed: the {string.Join(" and ", missing.Distinct()).ToLowerInvariant()} component has no configured precipitation factor.");
        }

        // One without the other cannot precipitate.
        if (calcium is null || phosphate is null)
            return new PrecipitationResult(0m, "This bag contains only one of calcium and phosphate, so there is nothing to precipitate.");

        if (totalVolumeMl is not { } volume || volume <= 0)
        {
            return new PrecipitationResult(
                null,
                "The calcium-phosphate product could not be computed: this bag's total volume is not known, and the product is a concentration.");
        }

        var litres = volume / 1000m;

        return new PrecipitationResult(decimal.Round(calcium.Value / litres * (phosphate.Value / litres), 3), string.Empty);
    }
}

// ---- Configuring the limits ----------------------------------------------------------------------

public sealed record ListNutritionSafetyLimitsQuery(bool? IsActive = null)
    : IQuery<Result<IReadOnlyList<NutritionSafetyLimitDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class ListNutritionSafetyLimitsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListNutritionSafetyLimitsQuery, Result<IReadOnlyList<NutritionSafetyLimitDto>>>
{
    public async Task<Result<IReadOnlyList<NutritionSafetyLimitDto>>> Handle(
        ListNutritionSafetyLimitsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.NutritionSafetyLimits.AsNoTracking();

        if (request.IsActive is { } isActive)
            query = query.Where(l => l.IsActive == isActive);

        var rows = await query
            .Select(l => new NutritionSafetyLimitDto(l.Id, l.LimitType, l.AccessRoute, l.MaximumValue, l.Reference, l.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<NutritionSafetyLimitDto>>(
            rows.OrderBy(l => l.LimitType).ThenBy(l => l.AccessRoute).ToList());
    }
}

/// <summary>
/// Sets one hard limit (spec §36). On <c>pharmacy:compounding:publish</c>, the same grant that
/// publishes a formula version and governs a nutrition factor: these numbers decide whether a bag may
/// be made at all.
/// </summary>
public sealed record SaveNutritionSafetyLimitCommand(
    Guid? Id,
    NutritionSafetyLimitType LimitType,
    NutritionAccessRoute? AccessRoute,
    decimal MaximumValue,
    string? Reference) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "NutritionSafetyLimit";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveNutritionSafetyLimitCommandValidator : AbstractValidator<SaveNutritionSafetyLimitCommand>
{
    public SaveNutritionSafetyLimitCommandValidator()
    {
        RuleFor(x => x.MaximumValue).GreaterThan(0);
        RuleFor(x => x.Reference).MaximumLength(500);
        RuleFor(x => x.AccessRoute).NotNull()
            .When(x => x.LimitType is NutritionSafetyLimitType.Osmolarity)
            .WithMessage("An osmolarity ceiling has to name the access route it applies to.");
    }
}

public sealed class SaveNutritionSafetyLimitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveNutritionSafetyLimitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveNutritionSafetyLimitCommand request, CancellationToken cancellationToken)
    {
        var duplicate = await dbContext.NutritionSafetyLimits.AsNoTracking()
            .AnyAsync(
                l => l.LimitType == request.LimitType
                     && l.AccessRoute == request.AccessRoute
                     && (request.Id == null || l.Id != request.Id),
                cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "NutritionSafetyLimit.Duplicate",
                "That limit is already configured for this access route. Two ceilings for one thing is how the lower one stops being enforced."));
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.NutritionSafetyLimits.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("NutritionSafetyLimit.NotFound", "That limit no longer exists."));

                existing.Update(request.MaximumValue, request.Reference);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var limit = NutritionSafetyLimit.Create(
                request.LimitType, request.MaximumValue, request.AccessRoute, request.Reference);

            await unitOfWork.Repository<NutritionSafetyLimit>().AddAsync(limit, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(limit.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("NutritionSafetyLimit.Invalid", ex.Message));
        }
    }
}

public sealed record SetNutritionSafetyLimitActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:publish";

    public string EntityName => "NutritionSafetyLimit";

    public string? EntityId => Id.ToString();
}

public sealed class SetNutritionSafetyLimitActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetNutritionSafetyLimitActiveCommand, Result>
{
    public async Task<Result> Handle(SetNutritionSafetyLimitActiveCommand request, CancellationToken cancellationToken)
    {
        var limit = await dbContext.NutritionSafetyLimits.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);

        if (limit is null)
            return Result.Failure(Error.NotFound("NutritionSafetyLimit.NotFound", "That limit no longer exists."));

        if (request.IsActive)
            limit.Activate();
        else
            limit.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- The access route ----------------------------------------------------------------------------

public sealed record SetNutritionAccessRouteCommand(Guid CompoundingOrderId, NutritionAccessRoute? AccessRoute)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "CompoundingOrder";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class SetNutritionAccessRouteCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetNutritionAccessRouteCommand, Result>
{
    public async Task<Result> Handle(SetNutritionAccessRouteCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.CompoundingOrders
            .FirstOrDefaultAsync(o => o.Id == request.CompoundingOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("CompoundingOrder.NotFound", "That compounding order no longer exists."));

        try
        {
            order.SetNutritionAccessRoute(request.AccessRoute);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundingOrder.CannotSetAccessRoute", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record NutritionSafetyQuery(Guid CompoundingOrderId)
    : IQuery<Result<NutritionSafetyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class NutritionSafetyQueryHandler(INutritionSafetyEvaluator evaluator)
    : IRequestHandler<NutritionSafetyQuery, Result<NutritionSafetyDto>>
{
    public async Task<Result<NutritionSafetyDto>> Handle(NutritionSafetyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await evaluator.EvaluateAsync(request.CompoundingOrderId, cancellationToken));
}

// ---- The factor snapshot -------------------------------------------------------------------------

/// <summary>
/// Copies the governed factors that produced a bag's totals onto the preparation (spec §36).
///
/// <para>
/// A <see cref="NutritionComponentProfile"/> is edited in place, so "which version was in force" has
/// no answer to read back. What somebody actually asks about a bag made last month is "what numbers
/// produced these totals", and that is what this keeps. A component with no active profile is copied
/// too, with null factors, because a record that quietly omitted it would read as complete.
/// </para>
/// </summary>
internal static class NutritionFactorSnapshot
{
    internal static async Task<IReadOnlyList<PreparationNutritionFactor>> CaptureAsync(
        IApplicationDbContext dbContext,
        Guid compoundingOrderId,
        Guid preparationId,
        CancellationToken cancellationToken)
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
            return [];

        var componentIds = components.Select(c => c.NutritionComponentItemId).Distinct().ToList();

        var profiles = await dbContext.NutritionComponentProfiles.AsNoTracking()
            .Where(p => p.IsActive && componentIds.Contains(p.NutritionComponentItemId))
            .ToListAsync(cancellationToken);

        return components.Select(component =>
        {
            var profile = profiles.FirstOrDefault(p =>
                p.NutritionComponentItemId == component.NutritionComponentItemId && p.UnitItemId == component.UnitItemId);

            return PreparationNutritionFactor.Create(
                preparationId,
                component.NutritionComponentItemId,
                component.Name ?? string.Empty,
                component.UnitItemId,
                component.Amount,
                profile?.Id,
                profile?.KilocaloriesPerUnit,
                profile?.MilliosmolesPerUnit,
                profile?.MillilitresPerUnit,
                profile?.Role ?? NutritionComponentRole.Other,
                profile?.PrecipitationFactorPerUnit);
        }).ToList();
    }
}
