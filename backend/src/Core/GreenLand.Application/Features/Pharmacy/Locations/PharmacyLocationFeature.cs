using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Locations;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PharmacyLocationDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    PharmacyServiceType ServiceType,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    Guid? WarehouseLocationId,
    string? WarehouseLocationName,
    Guid? ResponsiblePharmacistUserId,
    string? ResponsiblePharmacistName,
    bool OperatesAroundTheClock,
    TimeOnly? OpensAt,
    TimeOnly? ClosesAt,
    bool AllowsControlledDrugs,
    bool AllowsHazardous,
    bool AllowsCompounding,
    int FulfillmentPriority,
    bool IsActive,
    bool ReservesAllVerifiedOrders,
    // The routing configuration (HIS-091/HIS-076), readable since HIS-198. PharmacyRoutingService has
    // always read these; until now nothing could write them, so it read the same empty answer every time.
    Guid? AfterHoursFallbackLocationId,
    bool RequiresAfterHoursOverrideReason,
    Guid? SupplyingWarehouseId);

// The week is deliberately NOT on this DTO. It backs a list screen, and a collection projection inside
// this multi-join query does not translate; loading each location's week here would also be the per-row
// fan-out the warehouse labels above are joined to avoid. A screen that needs the week reads the location.

/// <summary>A day's window as a caller supplies it.</summary>
public sealed record PharmacyLocationHoursInput(DayOfWeek Day, TimeOnly OpensAt, TimeOnly ClosesAt);

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListPharmacyLocationsQuery(
    string? Search = null,
    PharmacyServiceType? ServiceType = null,
    bool? IsActive = null) : IQuery<Result<IReadOnlyList<PharmacyLocationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:locations:read";
}

public sealed record GetPharmacyLocationQuery(Guid Id)
    : IQuery<Result<PharmacyLocationDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:locations:read";
}

internal static class PharmacyLocationProjection
{
    /// <summary>
    /// Resolves the Inventory warehouse/location labels and the responsible pharmacist name in the
    /// same query, so a screen never has to fan out per row to name the warehouse it points at.
    ///
    /// <para>
    /// <b>The caller supplies the already filtered and ordered source, and that is load-bearing rather
    /// than stylistic (HIS-214).</b> This projection builds a <b>positional record</b>, and a positional
    /// constructor compiles to a <c>NewExpression</c> whose <c>Members</c> is null -- unlike an anonymous
    /// type, which records which property each argument belongs to. So EF has nothing to bind a later
    /// <c>dto.FulfillmentPriority</c> back to, and <b>any <c>Where</c>, <c>OrderBy</c> or
    /// <c>FirstOrDefault</c> applied to the RESULT of this method fails to translate</b> -- which is
    /// exactly how both pharmacy-location screens came to return a 500. Filter and order
    /// <see cref="PharmacyLocation"/> itself, then project once, last.
    /// </para>
    /// </summary>
    internal static IQueryable<PharmacyLocationDto> Project(
        IApplicationDbContext dbContext, IQueryable<PharmacyLocation> locations) =>
        from location in locations
        join warehouse in dbContext.Warehouses.AsNoTracking() on location.WarehouseId equals warehouse.Id
        from storage in dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => l.Id == location.WarehouseLocationId).DefaultIfEmpty()
        from pharmacist in dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == location.ResponsiblePharmacistUserId).DefaultIfEmpty()
        select new PharmacyLocationDto(
            location.Id,
            location.Code,
            location.NameEn,
            location.NameAr,
            location.ServiceType,
            location.WarehouseId,
            warehouse.Code,
            warehouse.Name,
            warehouse.ArabicName,
            location.WarehouseLocationId,
            storage != null ? storage.Name : null,
            location.ResponsiblePharmacistUserId,
            pharmacist != null ? pharmacist.Name.FirstName + " " + pharmacist.Name.LastName : null,
            location.OperatesAroundTheClock,
            location.OpensAt,
            location.ClosesAt,
            location.AllowsControlledDrugs,
            location.AllowsHazardous,
            location.AllowsCompounding,
            location.FulfillmentPriority,
            location.IsActive,
            location.ReservesAllVerifiedOrders,
            location.AfterHoursFallbackLocationId,
            location.RequiresAfterHoursOverrideReason,
            location.SupplyingWarehouseId);
}

public sealed class ListPharmacyLocationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPharmacyLocationsQuery, Result<IReadOnlyList<PharmacyLocationDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyLocationDto>>> Handle(
        ListPharmacyLocationsQuery request, CancellationToken cancellationToken)
    {
        // Every filter and the ordering are applied to the ENTITY, and the projection runs last. The
        // other way round -- which is how this shipped -- does not translate at all: see the note on
        // PharmacyLocationProjection.Project. Nothing here is client-evaluated; the shape of the SQL is
        // the same as it was always meant to be.
        var locations = dbContext.PharmacyLocations.AsNoTracking();

        if (request.ServiceType is { } serviceType)
            locations = locations.Where(l => l.ServiceType == serviceType);

        if (request.IsActive is { } isActive)
            locations = locations.Where(l => l.IsActive == isActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            locations = locations.Where(l =>
                l.Code.ToLower().Contains(term)
                || l.NameEn.ToLower().Contains(term)
                || (l.NameAr != null && l.NameAr.ToLower().Contains(term)));
        }

        var rows = await PharmacyLocationProjection
            .Project(dbContext, locations.OrderBy(l => l.FulfillmentPriority).ThenBy(l => l.NameEn))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyLocationDto>>(rows);
    }
}

public sealed class GetPharmacyLocationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPharmacyLocationQuery, Result<PharmacyLocationDto>>
{
    public async Task<Result<PharmacyLocationDto>> Handle(
        GetPharmacyLocationQuery request, CancellationToken cancellationToken)
    {
        // The id goes on the ENTITY, not on the projected row -- the same reason as the list handler.
        var row = await PharmacyLocationProjection
            .Project(dbContext, dbContext.PharmacyLocations.AsNoTracking().Where(l => l.Id == request.Id))
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? Result.Failure<PharmacyLocationDto>(Error.NotFound(
                "PharmacyLocation.NotFound", "The requested pharmacy location does not exist."))
            : Result.Success(row);
    }
}

// ---- Warehouse lookup ------------------------------------------------------------------------

public sealed record PharmacyWarehouseDto(Guid Id, string Code, string Name, string? ArabicName);

/// <summary>
/// The Inventory warehouses a pharmacy location can be attached to (spec §4). Read-only and gated by
/// the pharmacy permission, so configuring a pharmacy location does not require a general Inventory
/// grant (spec §47); the warehouse master itself stays Inventory-owned.
/// </summary>
public sealed record SearchPharmacyWarehousesQuery(string? Search, int Limit = 20)
    : IQuery<Result<IReadOnlyList<PharmacyWarehouseDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:locations:read";
}

public sealed class SearchPharmacyWarehousesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SearchPharmacyWarehousesQuery, Result<IReadOnlyList<PharmacyWarehouseDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyWarehouseDto>>> Handle(
        SearchPharmacyWarehousesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Warehouses.AsNoTracking().Where(w => w.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(w =>
                w.Code.ToLower().Contains(term)
                || w.Name.ToLower().Contains(term)
                || (w.ArabicName != null && w.ArabicName.ToLower().Contains(term)));
        }

        var rows = await query
            .OrderBy(w => w.Name)
            .Take(Math.Clamp(request.Limit, 1, 50))
            .Select(w => new PharmacyWarehouseDto(w.Id, w.Code, w.Name, w.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PharmacyWarehouseDto>>(rows);
    }
}

// ---- Create / update -------------------------------------------------------------------------

public sealed record SavePharmacyLocationCommand(
    Guid? Id,
    string Code,
    string NameEn,
    string? NameAr,
    PharmacyServiceType ServiceType,
    Guid WarehouseId,
    Guid? WarehouseLocationId,
    Guid? ResponsiblePharmacistUserId,
    bool OperatesAroundTheClock,
    TimeOnly? OpensAt,
    TimeOnly? ClosesAt,
    bool AllowsControlledDrugs,
    bool AllowsHazardous,
    bool AllowsCompounding,
    int FulfillmentPriority,
    bool ReservesAllVerifiedOrders = false,
    // HIS-198. Four setters on PharmacyLocation had callers only in tests/, so after-hours routing was
    // implemented, read by PharmacyRoutingService in production, and impossible to switch on: the fallback
    // query matched nothing, the fallback branch was never taken, the override-reason flag was always
    // false, and the weekly-hours collection was always empty. The entity's own comment is the
    // indictment -- "an order queued at a locked door at 3 a.m. is worse than one nobody routed."
    //
    // Null means LEAVE AS IS for all four, so a caller that does not yet send them cannot silently clear
    // a configured fallback. Clearing is still expressible, and by the domain's own convention:
    // SetAfterHoursFallback and SetSupplyingWarehouse both read Guid.Empty as "no value", so passing
    // Guid.Empty clears. An EMPTY weekly-hours list clears the week; a null one leaves it alone.
    Guid? AfterHoursFallbackLocationId = null,
    bool? RequiresAfterHoursOverrideReason = null,
    Guid? SupplyingWarehouseId = null,
    IReadOnlyList<PharmacyLocationHoursInput>? WeeklyHours = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:locations:write";

    public string EntityName => "PharmacyLocation";

    public string? EntityId => Id?.ToString();
}

public sealed class SavePharmacyLocationCommandValidator : AbstractValidator<SavePharmacyLocationCommand>
{
    public SavePharmacyLocationCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.ServiceType).IsInEnum();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.FulfillmentPriority).InclusiveBetween(1, 1000);
        RuleFor(x => x.OpensAt).NotNull().When(x => !x.OperatesAroundTheClock && x.ClosesAt is not null);
        RuleFor(x => x.ClosesAt).NotNull().When(x => !x.OperatesAroundTheClock && x.OpensAt is not null);
        RuleForEach(x => x.WeeklyHours).ChildRules(window =>
        {
            window.RuleFor(w => w.Day).IsInEnum();
            // The same rule the entity states: opening and closing at the same minute is not a day's hours.
            // A window whose end is before its start is legitimate -- it spans midnight.
            window.RuleFor(w => w.ClosesAt).NotEqual(w => w.OpensAt)
                .WithMessage("Opening and closing at the same minute is not a day's hours.");
        });
        RuleFor(x => x.WeeklyHours)
            .Must(hours => hours is null || hours.Select(w => w.Day).Distinct().Count() == hours.Count)
            .WithMessage("A day can have only one window.");
    }
}

public sealed class SavePharmacyLocationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SavePharmacyLocationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SavePharmacyLocationCommand request, CancellationToken cancellationToken)
    {
        var warehouseExists = await dbContext.Warehouses.AsNoTracking()
            .AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
        {
            return Result.Failure<Guid>(Error.Validation(
                "PharmacyLocation.InvalidWarehouse", "The specified Inventory warehouse does not exist."));
        }

        if (request.WarehouseLocationId is { } storageId)
        {
            var storageValid = await dbContext.WarehouseLocations.AsNoTracking()
                .AnyAsync(l => l.Id == storageId && l.WarehouseId == request.WarehouseId, cancellationToken);

            if (!storageValid)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "PharmacyLocation.InvalidWarehouseLocation",
                    "The specified storage location does not belong to the selected warehouse."));
            }
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var codeTaken = await dbContext.PharmacyLocations.AsNoTracking()
            .AnyAsync(l => l.Code == code && (request.Id == null || l.Id != request.Id), cancellationToken);

        if (codeTaken)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PharmacyLocation.DuplicateCode", $"A pharmacy location with code '{code}' already exists."));
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.PharmacyLocations.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));
                }

                existing.Update(
                    request.NameEn, request.NameAr, request.ServiceType, request.WarehouseId,
                    request.WarehouseLocationId, request.ResponsiblePharmacistUserId,
                    request.OperatesAroundTheClock, request.OpensAt, request.ClosesAt,
                    request.AllowsControlledDrugs, request.AllowsHazardous, request.AllowsCompounding,
                    request.FulfillmentPriority);
                existing.SetReservesAllVerifiedOrders(request.ReservesAllVerifiedOrders);
                ApplyRoutingScalars(existing, request);
                await ReplaceWeeklyHoursAsync(existing, request, cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Success(existing.Id);
            }

            var location = PharmacyLocation.Create(
                code, request.NameEn, request.ServiceType, request.WarehouseId, request.NameAr,
                request.WarehouseLocationId, request.ResponsiblePharmacistUserId,
                request.OperatesAroundTheClock, request.OpensAt, request.ClosesAt,
                request.AllowsControlledDrugs, request.AllowsHazardous, request.AllowsCompounding,
                request.FulfillmentPriority);
            location.SetReservesAllVerifiedOrders(request.ReservesAllVerifiedOrders);
            ApplyRoutingScalars(location, request);

            await unitOfWork.Repository<PharmacyLocation>().AddAsync(location, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            // After the insert, so the rows have a location that exists to point at.
            await ReplaceWeeklyHoursAsync(location, request, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(location.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyLocation.InvalidRequest", ex.Message));
        }
    }

    /// <summary>
    /// Three of the four HIS-091/HIS-076 setters, called the way <c>SetReservesAllVerifiedOrders</c> above
    /// already is (HIS-198). Each is applied only when the caller supplied it; the domain's own
    /// <c>Guid.Empty</c> convention is what clears a fallback or a supplying store.
    ///
    /// <para>
    /// The setters refuse a location that is its own fallback, and a pharmacy that requisitions from its
    /// own store. Both throw <see cref="ArgumentException"/>, which the caller above already maps to a
    /// validation failure, so those two invariants keep their messages instead of being restated here.
    /// </para>
    /// </summary>
    private static void ApplyRoutingScalars(PharmacyLocation location, SavePharmacyLocationCommand request)
    {
        if (request.AfterHoursFallbackLocationId is { } fallbackId)
            location.SetAfterHoursFallback(fallbackId);

        if (request.RequiresAfterHoursOverrideReason is { } requiresReason)
            location.SetRequiresAfterHoursOverrideReason(requiresReason);

        if (request.SupplyingWarehouseId is { } supplyingWarehouseId)
            location.SetSupplyingWarehouse(supplyingWarehouseId);
    }

    /// <summary>
    /// Rewrites the week, when the caller supplied one. A null list leaves the existing week alone; an
    /// empty one clears it, which returns the location to being governed by <c>OpensAt</c>/<c>ClosesAt</c>.
    ///
    /// <para>
    /// Delete-then-insert with a save in between, rather than letting <c>SetWeeklyHours</c>'s
    /// <c>Clear()</c> stand on its own: <c>PharmacyLocationHours</c> has a <b>filtered unique index on
    /// (PharmacyLocationId, Day)</b> and the entity soft-deletes, so a removal is an update and the old and
    /// new rows for the same weekday would collide inside one batch. Same shape, and the same reason, as
    /// <c>MedicationConceptFeature.ReplaceChildrenAsync</c>.
    /// </para>
    ///
    /// <para>
    /// The rows are added to the set explicitly as well as handed to the entity: a child whose id is
    /// assigned in the domain and given to an already-tracked parent is inferred <c>Modified</c>, and its
    /// insert becomes an UPDATE against a row that is not there.
    /// </para>
    /// </summary>
    private async Task ReplaceWeeklyHoursAsync(
        PharmacyLocation location, SavePharmacyLocationCommand request, CancellationToken cancellationToken)
    {
        if (request.WeeklyHours is not { } weeklyHours)
            return;

        var existingHours = await dbContext.PharmacyLocationHours
            .Where(h => h.PharmacyLocationId == location.Id)
            .ToListAsync(cancellationToken);

        if (existingHours.Count > 0)
        {
            dbContext.PharmacyLocationHours.RemoveRange(existingHours);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var replacement = weeklyHours
            .Select(w => PharmacyLocationHours.Create(location.Id, w.Day, w.OpensAt, w.ClosesAt))
            .ToList();

        location.SetWeeklyHours(replacement);
        dbContext.PharmacyLocationHours.AddRange(replacement);
    }
}

// ---- Activation ------------------------------------------------------------------------------

public sealed record SetPharmacyLocationActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:locations:write";

    public string EntityName => "PharmacyLocation";

    public string? EntityId => Id.ToString();
}

public sealed class SetPharmacyLocationActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetPharmacyLocationActiveCommand, Result>
{
    public async Task<Result> Handle(SetPharmacyLocationActiveCommand request, CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);

        if (location is null)
            return Result.Failure(Error.NotFound("PharmacyLocation.NotFound", "The requested pharmacy location does not exist."));

        if (request.IsActive)
            location.Activate();
        else
            location.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
