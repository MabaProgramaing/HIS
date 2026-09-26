using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Policy ----------------------------------------------------------------------------------

public sealed record PharmacyReservationPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    bool ReserveControlled,
    bool ReserveHighAlert,
    bool ReserveHighCost,
    decimal? HighCostUnitThreshold,
    bool ReserveAllByDefault,
    int ReservationTtlHours,
    // "Facility" (its own row), "Enterprise" (the default row) or "BuiltIn".
    string Source);
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record GetPharmacyReservationPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<PharmacyReservationPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class GetPharmacyReservationPolicyQueryHandler(IPharmacyReservationPolicyResolver resolver)
    : IRequestHandler<GetPharmacyReservationPolicyQuery, Result<PharmacyReservationPolicyDto>>
{
    public async Task<Result<PharmacyReservationPolicyDto>> Handle(GetPharmacyReservationPolicyQuery request, CancellationToken cancellationToken) =>
        Result.Success(await resolver.ResolveAsync(request.FacilityId, cancellationToken));
}

/// <summary>Creates or updates the reservation policy for a facility (null = enterprise default); the location-configuration grant.</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record SavePharmacyReservationPolicyCommand(
    Guid? FacilityId,
    bool ReserveControlled,
    bool ReserveHighAlert,
    bool ReserveHighCost,
    decimal? HighCostUnitThreshold,
    bool ReserveAllByDefault,
    int ReservationTtlHours) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:locations:write";

    public string EntityName => "PharmacyReservationPolicy";

    public string? EntityId => FacilityId?.ToString();
}

public sealed class SavePharmacyReservationPolicyCommandValidator : AbstractValidator<SavePharmacyReservationPolicyCommand>
{
    public SavePharmacyReservationPolicyCommandValidator()
    {
        RuleFor(x => x.ReservationTtlHours).InclusiveBetween(1, 24 * 30);
        RuleFor(x => x.HighCostUnitThreshold).GreaterThanOrEqualTo(0).When(x => x.HighCostUnitThreshold is not null);
        RuleFor(x => x.HighCostUnitThreshold).NotNull().When(x => x.ReserveHighCost)
            .WithMessage("Reserving high-cost medications needs a unit-cost threshold.");
    }
}

public sealed class SavePharmacyReservationPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SavePharmacyReservationPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SavePharmacyReservationPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyReservationPolicy.InvalidFacility", "The facility does not exist."));
        }

        var existing = await dbContext.PharmacyReservationPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId, cancellationToken);

        try
        {
            if (existing is null)
            {
                existing = PharmacyReservationPolicy.Create(
                    request.FacilityId, request.ReserveControlled, request.ReserveHighAlert, request.ReserveHighCost,
                    request.HighCostUnitThreshold, request.ReserveAllByDefault, request.ReservationTtlHours);
                await unitOfWork.Repository<PharmacyReservationPolicy>().AddAsync(existing, cancellationToken);
            }
            else
            {
                existing.Update(
                    request.ReserveControlled, request.ReserveHighAlert, request.ReserveHighCost,
                    request.HighCostUnitThreshold, request.ReserveAllByDefault, request.ReservationTtlHours);
                existing.Activate();
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyReservationPolicy.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}

public interface IPharmacyReservationPolicyResolver
{
    Task<PharmacyReservationPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class PharmacyReservationPolicyResolver(IApplicationDbContext dbContext) : IPharmacyReservationPolicyResolver
{
    public async Task<PharmacyReservationPolicyDto> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PharmacyReservationPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault(p => p.FacilityId != null && p.FacilityId == facilityId)
                  ?? rows.FirstOrDefault(p => p.FacilityId == null);

        if (row is null)
        {
            var b = PharmacyReservationPolicy.BuiltIn;
            return new PharmacyReservationPolicyDto(null, null, b.ReserveControlled, b.ReserveHighAlert, b.ReserveHighCost, b.HighCostUnitThreshold, b.ReserveAllByDefault, b.TtlHours, "BuiltIn");
        }

        return new PharmacyReservationPolicyDto(
            row.Id, row.FacilityId, row.ReserveControlled, row.ReserveHighAlert, row.ReserveHighCost, row.HighCostUnitThreshold,
            row.ReserveAllByDefault, row.ReservationTtlHours, row.FacilityId is null ? "Enterprise" : "Facility");
    }
}

// ---- Service ---------------------------------------------------------------------------------

/// <summary>The outcome of asking for a hold at verification: what happened and why, for the verification's record and the log.</summary>
public sealed record PharmacyReservationOutcome(bool Reserved, Guid? ReservationId, decimal? StockQuantity, string Reason);

/// <summary>
/// The pharmacy's side of a stock reservation (spec §8.1; HIS-074). Pharmacy decides <em>whether</em>
/// (policy), <em>what</em> (the preferred product's item, the FEFO-suggested lot, the requested
/// quantity in stock units) and <em>for whom</em> (the order is the business reference); Inventory
/// owns the hold through <see cref="IInventoryStockGateway"/>. Verification never fails for want of
/// stock: a hold that cannot be placed is recorded as not placed and the dispense goes on as before.
/// </summary>
public interface IPharmacyReservationService
{
    Task<PharmacyReservationOutcome> ReserveForVerifiedOrderAsync(PharmacyOrder order, CancellationToken cancellationToken);

    /// <summary>Gives the order's hold back. Safe on an order without one, and on a hold already consumed or released.</summary>
    Task ReleaseForOrderAsync(PharmacyOrder order, bool expired, CancellationToken cancellationToken);
}

public static class PharmacyReservationConstants
{
    public const string SourceReferenceType = "PharmacyOrder";
}

public sealed class PharmacyReservationService(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IPharmacyReservationPolicyResolver policyResolver,
    IPharmacyUnitConversionService unitConversions,
    ILotSelectionService lotSelection,
    IDateTimeProvider clock,
    ILogger<PharmacyReservationService> logger) : IPharmacyReservationService
{
    public async Task<PharmacyReservationOutcome> ReserveForVerifiedOrderAsync(PharmacyOrder order, CancellationToken cancellationToken)
    {
        if (order.StockReservationId is { } already)
            return new PharmacyReservationOutcome(true, already, order.ReservedStockQuantity, "Already reserved.");

        if (order.MedicationConceptId is not { } conceptId || order.PharmacyLocationId is not { } locationId)
            return NotReserved("The order has no medication or no location yet.");

        if (order.RequestedQuantity is not { } requested || requested <= 0)
            return NotReserved("The order carries no requested quantity to hold.");

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == locationId)
            .Select(l => new
            {
                l.WarehouseId, l.WarehouseLocationId, l.ReservesAllVerifiedOrders,
                FacilityId = dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return NotReserved("The order's location does not exist.");

        var concept = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == conceptId)
            .Select(c => new { c.IsControlled, c.IsHighAlert })
            .FirstOrDefaultAsync(cancellationToken);

        if (concept is null)
            return NotReserved("The medication does not exist.");

        // The product the hold is on: the facility's preferred product, else the enterprise default,
        // else the one active product -- the same choice the dispense would make by default.
        var preferred = await PreferredProductAsync(conceptId, location.FacilityId, cancellationToken);

        if (preferred is not { } product)
            return NotReserved("No dispensable product is linked to the medication.");

        var policy = await policyResolver.ResolveAsync(location.FacilityId, cancellationToken);

        var isHighCost = policy.ReserveHighCost && policy.HighCostUnitThreshold is { } threshold
            && await dbContext.ItemCostStates.AsNoTracking()
                .AnyAsync(c => c.ItemId == product.InventoryItemId && c.WarehouseId == location.WarehouseId && c.AverageUnitCost >= threshold, cancellationToken);

        var shouldReserve = policy.ReserveAllByDefault
                            || location.ReservesAllVerifiedOrders
                            || (policy.ReserveControlled && concept.IsControlled)
                            || (policy.ReserveHighAlert && concept.IsHighAlert)
                            || isHighCost;

        if (!shouldReserve)
            return NotReserved("Policy does not hold stock for this medication at this location.");

        var profile = await unitConversions.GetProfileAsync(product.Id, cancellationToken);
        if (profile.IsFailure)
            return NotReserved(profile.FirstError.Message);

        // The order's own unit, not "whatever the product's default is" (HIS-110). Passing null here
        // was the convention that made an order for 30 tablets and an order for 30 boxes look
        // identical to the shelf; a null unit still falls back to the default, so orders written
        // before the unit was recorded hold exactly what they always held.
        var stockQuantity = unitConversions.ToStockUnits(profile.Value, requested, order.QuantityUnitOfMeasureId);
        if (stockQuantity.IsFailure)
            return NotReserved(stockQuantity.FirstError.Message);

        // The lot the dispense would draw from under the medication's rule (HIS-073); a hold with no
        // lot on a lot-tracked item would sit in a bucket the shelf does not have.
        var suggestion = await lotSelection.EvaluateAsync(product.Id, locationId, order.Id, cancellationToken);
        var lotId = suggestion.IsSuccess ? suggestion.Value.SuggestedStockLotId : null;

        if (lotId is null)
            return NotReserved("No eligible lot to hold at this location.");

        var expiresAt = clock.UtcNow.AddHours(policy.ReservationTtlHours);

        var reserved = await stockGateway.ReserveAsync(
            new StockReservationRequest(
                product.InventoryItemId, location.WarehouseId, stockQuantity.Value,
                SourceKey: $"PHARM-ORD-{order.Id:N}",
                SourceReferenceType: PharmacyReservationConstants.SourceReferenceType,
                SourceReferenceId: order.Id,
                Type: ReservationType.Patient,
                StockLotId: lotId,
                LocationId: location.WarehouseLocationId,
                ExpiresAt: expiresAt,
                Notes: $"Pharmacy order {order.Id:N}; patient {order.PatientId:N}; encounter {order.EncounterId:N}"),
            cancellationToken);

        if (reserved.IsFailure)
        {
            logger.LogInformation(
                "Pharmacy order {OrderId} was verified without a stock hold: {Reason}", order.Id, reserved.FirstError.Message);
            return NotReserved(reserved.FirstError.Message);
        }

        order.AttachReservation(reserved.Value, stockQuantity.Value);

        return new PharmacyReservationOutcome(true, reserved.Value, stockQuantity.Value, $"Held {stockQuantity.Value} until {expiresAt:u}.");
    }

    public async Task ReleaseForOrderAsync(PharmacyOrder order, bool expired, CancellationToken cancellationToken)
    {
        if (order.StockReservationId is not { } reservationId)
            return;

        var released = await stockGateway.ReleaseReservationAsync(reservationId, expired, cancellationToken);

        if (released.IsFailure)
            logger.LogWarning("Reservation {ReservationId} of pharmacy order {OrderId} could not be released: {Error}", reservationId, order.Id, released.FirstError.Message);

        order.ClearReservation();
    }

    private static PharmacyReservationOutcome NotReserved(string reason) => new(false, null, null, reason);

    private async Task<(Guid Id, Guid InventoryItemId)?> PreferredProductAsync(Guid conceptId, Guid? facilityId, CancellationToken cancellationToken)
    {
        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.MedicationConceptId == conceptId && p.IsActive)
            .Select(p => new { p.Id, p.InventoryItemId, p.IsPreferred })
            .ToListAsync(cancellationToken);

        if (products.Count == 0)
            return null;

        if (facilityId is { } facility)
        {
            var facilityChoice = await dbContext.MedicationProductFacilityPreferences.AsNoTracking()
                .Where(f => f.MedicationConceptId == conceptId && f.FacilityId == facility)
                .Select(f => (Guid?)f.MedicationProductId)
                .FirstOrDefaultAsync(cancellationToken);

            var chosen = products.FirstOrDefault(p => p.Id == facilityChoice);
            if (chosen is not null)
                return (chosen.Id, chosen.InventoryItemId);
        }

        var preferred = products.FirstOrDefault(p => p.IsPreferred) ?? (products.Count == 1 ? products[0] : null);

        return preferred is null ? null : (preferred.Id, preferred.InventoryItemId);
    }
}

// ---- Sweep -----------------------------------------------------------------------------------

/// <summary>
/// The hourly Hangfire job (registered in <c>Program.cs</c>) behind the policy's TTL: every pharmacy
/// hold whose expiry has passed, and every hold whose order has since closed without a dispense,
/// goes back to the shelf. Inventory marks the first kind Expired and the second Released.
/// </summary>
public sealed class ReleaseExpiredPharmacyReservationsJob(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IDateTimeProvider clock,
    ILogger<ReleaseExpiredPharmacyReservationsJob> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var released = 0;

        try
        {
            var orders = await dbContext.PharmacyOrders
                .Where(o => o.StockReservationId != null)
                .ToListAsync(cancellationToken);

            foreach (var order in orders)
            {
                var reservation = await stockGateway.GetReservationAsync(order.StockReservationId!.Value, cancellationToken);

                if (reservation is null || reservation.Status != ReservationStatus.Active)
                {
                    // Consumed, released or gone: the order's pointer is stale, nothing to give back.
                    order.ClearReservation();
                    continue;
                }

                var expired = reservation.ExpiresAt is { } expiry && expiry <= now;

                if (!expired && !order.IsClosed)
                    continue;

                var result = await stockGateway.ReleaseReservationAsync(reservation.Id, expired, cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Could not release pharmacy reservation {ReservationId}: {Error}", reservation.Id, result.FirstError.Message);
                    continue;
                }

                order.ClearReservation();
                released++;
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            if (released > 0)
                logger.LogInformation("ReleaseExpiredPharmacyReservationsJob released {Count} pharmacy hold(s).", released);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ReleaseExpiredPharmacyReservationsJob failed.");
        }

        return released;
    }
}
