using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Return eligibility (spec §28; HIS-093) -----------------------------------------------------
//
// Before this, a return refused a restock for two reasons -- expired and recalled -- and accepted
// everything else on the word of whoever typed it. §28 lists five more, and every one of them is a
// fact the system already holds: whether the product is returnable, whether the packaging is intact,
// how long a refrigerated vial was out of storage (HIS-080's hand-over records exactly that),
// whether the preparation was made for one patient, and whether it is controlled.
//
// The policy proposes; the pharmacist still decides. What it buys is that the default is right and
// the exception is visible, which is the opposite of a system that silently restocks what it is
// handed.

public sealed record ReturnEligibilityPolicyDto(
    Guid? Id,
    Guid? FacilityId,
    int MaxMinutesOutOfStorage,
    int ReturnWindowHours,
    bool RequirePackagingIntact,
    string ScopeSource);

public interface IReturnEligibilityPolicyResolver
{
    Task<ReturnEligibilityPolicy> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class ReturnEligibilityPolicyResolver(IApplicationDbContext dbContext) : IReturnEligibilityPolicyResolver
{
    public const string BuiltInScope = "BuiltIn";

    /// <summary>
    /// The facility's row, then the enterprise row, then the built-in. The built-in is a real
    /// <see cref="ReturnEligibilityPolicy"/> rather than a set of constants so the evaluator has one
    /// shape to read and the screen has one thing to show.
    /// </summary>
    public async Task<ReturnEligibilityPolicy> ResolveAsync(Guid? facilityId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ReturnEligibilityPolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == null || p.FacilityId == facilityId))
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault(p => facilityId is not null && p.FacilityId == facilityId)
               ?? rows.FirstOrDefault(p => p.FacilityId == null)
               ?? ReturnEligibilityPolicy.Create(
                   null,
                   ReturnEligibilityPolicy.BuiltInMaxMinutesOutOfStorage,
                   ReturnEligibilityPolicy.BuiltInReturnWindowHours,
                   ReturnEligibilityPolicy.BuiltInRequirePackagingIntact);
    }
}

/// <summary>
/// Reads what is known about a dispense line and evaluates it (spec §28). Static for the same reason
/// as the other pharmacy gates: the return handler's constructor is already long.
/// </summary>
public static class ReturnEligibilityReader
{
    /// <summary>
    /// Gathers the facts §28 names for one dispense line. A line with no cold-chain hand-over has a
    /// null time out of storage, which the evaluator reads as "nobody knows" rather than "it was
    /// fine" -- the distinction that makes the check worth having.
    /// </summary>
    public static async Task<Dictionary<Guid, ReturnEligibilityInputs>> ForDispenseAsync(
        IApplicationDbContext dbContext,
        Guid dispenseId,
        DateTimeOffset now,
        bool? packagingIntact,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var lines = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == dispenseId)
            .Select(l => new
            {
                l.Id,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.StockLotId,
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => new { c.IsControlled, c.RequiresRefrigeration }).FirstOrDefault(),
                IsReturnable = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId)
                    .Select(p => (bool?)p.IsReturnable).FirstOrDefault(),
                Lot = dbContext.StockLots.Where(lot => lot.Id == l.StockLotId)
                    .Select(lot => new { lot.ExpiryDate, lot.IsRecallBlocked }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Id == dispenseId)
            .Select(d => new { d.FinalizedAt, d.PharmacyOrderId })
            .FirstOrDefaultAsync(cancellationToken);

        // The cold-chain hand-over for this dispense, where there was one (HIS-080).
        var minutesOutOfStorage = await dbContext.ColdChainHandoffs.AsNoTracking()
            .Where(h => h.DispenseId == dispenseId)
            .Select(h => (int?)h.MinutesOutOfStorage)
            .FirstOrDefaultAsync(cancellationToken);

        var hoursSince = dispense?.FinalizedAt is { } finalizedAt
            ? Math.Max(0, (now - finalizedAt).TotalHours)
            : 0;

        // A compounding order against the same pharmacy order means this was made for one patient.
        // Patient-specific by construction, whatever it looks like coming back.
        var patientSpecific = dispense is not null
            && await dbContext.CompoundingOrders.AsNoTracking()
                .AnyAsync(c => c.PharmacyOrderId == dispense.PharmacyOrderId, cancellationToken);

        return lines.ToDictionary(
            l => l.Id,
            l => new ReturnEligibilityInputs(
                IsExpired: l.Lot?.ExpiryDate is { } expiry && expiry < today,
                IsRecallBlocked: l.Lot?.IsRecallBlocked ?? false,
                IsProductReturnable: l.IsReturnable ?? true,
                IsControlled: l.Concept?.IsControlled ?? false,
                IsPatientSpecificPreparation: patientSpecific,
                RequiresRefrigeration: l.Concept?.RequiresRefrigeration ?? false,
                MinutesOutOfStorage: minutesOutOfStorage,
                PackagingIntact: packagingIntact,
                HoursSinceDispense: hoursSince));
    }
}

// ---- Policy governance -----------------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record ReturnEligibilityPolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<ReturnEligibilityPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:returns:read";
}

public sealed class ReturnEligibilityPolicyQueryHandler(
    IApplicationDbContext dbContext, IReturnEligibilityPolicyResolver resolver)
    : IRequestHandler<ReturnEligibilityPolicyQuery, Result<ReturnEligibilityPolicyDto>>
{
    public async Task<Result<ReturnEligibilityPolicyDto>> Handle(
        ReturnEligibilityPolicyQuery request, CancellationToken cancellationToken)
    {
        var policy = await resolver.ResolveAsync(request.FacilityId, cancellationToken);

        var persisted = await dbContext.ReturnEligibilityPolicies.AsNoTracking()
            .AnyAsync(p => p.Id == policy.Id, cancellationToken);

        return Result.Success(new ReturnEligibilityPolicyDto(
            persisted ? policy.Id : null,
            policy.FacilityId,
            policy.MaxMinutesOutOfStorage,
            policy.ReturnWindowHours,
            policy.RequirePackagingIntact,
            !persisted
                ? ReturnEligibilityPolicyResolver.BuiltInScope
                : policy.FacilityId is null ? "Enterprise" : "Facility"));
    }
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveReturnEligibilityPolicyCommand(
    int MaxMinutesOutOfStorage,
    int ReturnWindowHours,
    bool RequirePackagingIntact,
    Guid? FacilityId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:returns:govern";

    public string EntityName => "ReturnEligibilityPolicy";

    public string? EntityId => FacilityId?.ToString();

    public string? Summary =>
        $"Returns: at most {MaxMinutesOutOfStorage} min out of storage, within {ReturnWindowHours} h, "
        + $"packaging {(RequirePackagingIntact ? "must be" : "need not be")} confirmed intact";
}

public sealed class SaveReturnEligibilityPolicyCommandValidator : AbstractValidator<SaveReturnEligibilityPolicyCommand>
{
    public SaveReturnEligibilityPolicyCommandValidator()
    {
        RuleFor(x => x.MaxMinutesOutOfStorage).InclusiveBetween(0, 1440);
        RuleFor(x => x.ReturnWindowHours).InclusiveBetween(1, 8760);
    }
}

public sealed class SaveReturnEligibilityPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveReturnEligibilityPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveReturnEligibilityPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is { } facilityId
            && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == facilityId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", "The requested facility does not exist."));
        }

        var existing = await dbContext.ReturnEligibilityPolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId && p.IsActive, cancellationToken);

        try
        {
            if (existing is null)
            {
                var created = ReturnEligibilityPolicy.Create(
                    request.FacilityId, request.MaxMinutesOutOfStorage, request.ReturnWindowHours,
                    request.RequirePackagingIntact);

                await unitOfWork.Repository<ReturnEligibilityPolicy>().AddAsync(created, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(created.Id);
            }

            existing.Update(request.MaxMinutesOutOfStorage, request.ReturnWindowHours, request.RequirePackagingIntact);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ReturnEligibilityPolicy.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(existing.Id);
    }
}
