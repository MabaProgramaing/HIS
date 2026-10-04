using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Outpatient;

/// <summary>
/// The answer to "may this be filled now", with everything the caller needs to refuse it, record an
/// override, or count the fill afterwards.
/// </summary>
public sealed record RefillCheck(
    OutpatientPrescription? Prescription,
    OutpatientDispensingPolicyDto Policy,
    RefillBlockReason Block,
    DateTimeOffset? EarliestNextFill,
    string? DuplicateMedicationDisplay,
    DateTimeOffset? DuplicateDispensedAt)
{
    /// <summary>No prescription means no outpatient rules: an inpatient order is not refused by them.</summary>
    public bool Applies => Prescription is not null;

    public bool IsBlocked => Block is not RefillBlockReason.None;

    public bool IsOverridable => OutpatientRefillRules.IsOverridable(Block) && Policy.AllowPharmacistOverride;

    public RefillEligibilityDto ToDto(OutpatientPrescription prescription) => new(
        prescription.Id,
        Block,
        IsBlocked,
        IsOverridable,
        EarliestNextFill,
        prescription.FillsRemaining,
        prescription.FillsUsed + 1,
        DuplicateMedicationDisplay,
        DuplicateDispensedAt);
}

/// <summary>
/// The §13 refill rules as the dispensing path sees them (HIS-083). Shaped like
/// <c>IPharmaceuticalAcceptanceGate</c> and <c>IColdChainGate</c>: the dispense asks one question of
/// one seam, and the rules live where they can be tested on their own.
/// </summary>
public interface IOutpatientRefillGate
{
    /// <summary>
    /// Evaluates the prescription behind a pharmacy order, if there is one. A null
    /// <paramref name="order"/> or an order with no prescription comes back as "does not apply".
    /// </summary>
    Task<RefillCheck> CheckAsync(PharmacyOrder? order, OutpatientPrescription? known, CancellationToken cancellationToken);
}

public sealed class OutpatientRefillGate(
    IApplicationDbContext dbContext,
    IOutpatientDispensingPolicyResolver policies,
    IDateTimeProvider clock) : IOutpatientRefillGate
{
    public async Task<RefillCheck> CheckAsync(
        PharmacyOrder? order, OutpatientPrescription? known, CancellationToken cancellationToken)
    {
        var prescription = known;

        if (prescription is null && order is not null)
        {
            prescription = await dbContext.OutpatientPrescriptions.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PharmacyOrderId == order.Id, cancellationToken);
        }

        var facilityId = await CreateOutpatientPrescriptionCommandHandler.FacilityOfAsync(
            dbContext, order?.PharmacyLocationId, cancellationToken);
        var policy = await policies.ResolveAsync(facilityId, cancellationToken);

        if (prescription is null)
            return new RefillCheck(null, policy, RefillBlockReason.None, null, null, null);

        var now = clock.UtcNow;

        var duplicate = await FindDuplicateAsync(prescription, policy.DuplicateWindowDays, now, cancellationToken);

        var block = OutpatientRefillRules.Evaluate(
            prescription.Status,
            prescription.ValidFrom,
            prescription.ValidUntil,
            prescription.FillsRemaining,
            prescription.LastFilledAt,
            prescription.DaysSupply,
            policy.RefillTolerancePercent,
            now,
            duplicate is not null);

        return new RefillCheck(
            prescription,
            policy,
            block,
            OutpatientRefillRules.EarliestNextFill(prescription.LastFilledAt, prescription.DaysSupply, policy.RefillTolerancePercent),
            duplicate?.Display,
            duplicate?.At);
    }

    /// <summary>
    /// The same medicine going out to this patient on <em>another</em> prescription inside the
    /// window (spec §13). Deliberately across locations: the case the rule exists for is the patient
    /// who collects at the outpatient window in the morning and the satellite pharmacy in the
    /// afternoon, which is invisible to a per-location check.
    ///
    /// An unmapped prescription (no concept) cannot be compared structurally, and comparing names
    /// would be the guess the whole catalogue exists to avoid, so it is not checked.
    /// </summary>
    private async Task<(string Display, DateTimeOffset At)?> FindDuplicateAsync(
        OutpatientPrescription prescription, int windowDays, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (windowDays <= 0 || prescription.MedicationConceptId is not { } conceptId)
            return null;

        var since = now.AddDays(-windowDays);

        // The window is compared in memory: SQLite cannot compare a DateTimeOffset in SQL, and this
        // is the codebase's convention for that (see LotSelectionFeature).
        var candidates = await dbContext.OutpatientPrescriptionFills.AsNoTracking()
            .Where(f => dbContext.OutpatientPrescriptions.Any(
                p => p.Id == f.OutpatientPrescriptionId
                     && p.Id != prescription.Id
                     && p.PatientId == prescription.PatientId
                     && p.MedicationConceptId == conceptId))
            .Select(f => new
            {
                f.FilledAt,
                Display = dbContext.OutpatientPrescriptions
                    .Where(p => p.Id == f.OutpatientPrescriptionId)
                    .Select(p => dbContext.PharmacyOrders
                        .Where(o => o.Id == p.PharmacyOrderId)
                        .Select(o => o.MedicationDisplay)
                        .FirstOrDefault())
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var latest = candidates
            .Where(c => c.FilledAt >= since && c.FilledAt <= now)
            .OrderByDescending(c => c.FilledAt)
            .FirstOrDefault();

        return latest is null ? null : (latest.Display ?? string.Empty, latest.FilledAt);
    }
}
