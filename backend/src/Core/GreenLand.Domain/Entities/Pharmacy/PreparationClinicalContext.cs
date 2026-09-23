using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The patient parameters a hazardous or nutrition preparation is dosed against (spec §35, §36).
///
/// These are **imported** from the chart with the time they were measured, not retyped: a chemotherapy
/// dose calculated against last month's weight is the failure this record exists to make visible. The
/// pharmacist then verifies that the parameters are appropriate for this preparation, and that
/// verification is a separate, attributed act.
///
/// The system deliberately does not compute body surface area. BSA formulas are clinical policy, so
/// the governed formula is named from a catalog and the value comes with it; inventing one here would
/// be the system deciding a dose (spec §35 "dose formulas must be governed by qualified clinical
/// leadership").
/// </summary>
public sealed class PreparationClinicalContext : AuditableEntity
{
    public Guid CompoundingOrderId { get; private set; }

    public decimal? HeightCm { get; private set; }

    public decimal? WeightKg { get; private set; }

    /// <summary>When the height/weight were measured -- the whole point of importing rather than typing.</summary>
    public DateTimeOffset? MeasuredAt { get; private set; }

    /// <summary>The chart reading these came from, when they were imported rather than entered.</summary>
    public Guid? SourceVitalSignsId { get; private set; }

    public decimal? BodySurfaceAreaM2 { get; private set; }

    /// <summary>Which governed formula produced the BSA ("bsa-formula" catalog).</summary>
    public Guid? BsaFormulaItemId { get; private set; }

    public Guid? VerifiedByUserId { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? Notes { get; private set; }

    private PreparationClinicalContext()
    {
    }

    public static PreparationClinicalContext Create(Guid compoundingOrderId)
    {
        if (compoundingOrderId == Guid.Empty)
            throw new ArgumentException("A compounding order is required.", nameof(compoundingOrderId));

        return new PreparationClinicalContext { CompoundingOrderId = compoundingOrderId };
    }

    /// <summary>
    /// Records the parameters. Any change clears the verification: a pharmacist verified the numbers
    /// they saw, not whatever replaces them.
    /// </summary>
    public void RecordParameters(
        decimal? heightCm,
        decimal? weightKg,
        DateTimeOffset? measuredAt,
        Guid? sourceVitalSignsId,
        decimal? bodySurfaceAreaM2,
        Guid? bsaFormulaItemId,
        string? notes)
    {
        if (heightCm is <= 0)
            throw new ArgumentException("Height must be greater than zero.", nameof(heightCm));

        if (weightKg is <= 0)
            throw new ArgumentException("Weight must be greater than zero.", nameof(weightKg));

        if (bodySurfaceAreaM2 is <= 0)
            throw new ArgumentException("Body surface area must be greater than zero.", nameof(bodySurfaceAreaM2));

        // A BSA without the formula that produced it is a number nobody can check.
        if (bodySurfaceAreaM2 is not null && bsaFormulaItemId is null)
            throw new ArgumentException("A body surface area must name the formula it was calculated with.", nameof(bsaFormulaItemId));

        HeightCm = heightCm;
        WeightKg = weightKg;
        MeasuredAt = measuredAt;
        SourceVitalSignsId = sourceVitalSignsId;
        BodySurfaceAreaM2 = bodySurfaceAreaM2;
        BsaFormulaItemId = bsaFormulaItemId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        VerifiedByUserId = null;
        VerifiedAt = null;
    }

    public void Verify(Guid verifiedByUserId, DateTimeOffset verifiedAt)
    {
        if (verifiedByUserId == Guid.Empty)
            throw new ArgumentException("A verifying pharmacist is required.", nameof(verifiedByUserId));

        if (WeightKg is null && BodySurfaceAreaM2 is null)
            throw new InvalidOperationException("There is nothing to verify: record the patient parameters first.");

        VerifiedByUserId = verifiedByUserId;
        VerifiedAt = verifiedAt;
    }

    public bool IsVerified => VerifiedByUserId is not null;

    /// <summary>
    /// Whether the parameters are recent enough to dose against. Staleness is a policy number, so the
    /// caller supplies it rather than the entity assuming one.
    /// </summary>
    public bool IsFreshAt(DateTimeOffset asOf, TimeSpan maximumAge) => IsFresh(MeasuredAt, asOf, maximumAge);

    /// <summary>The same rule for a parameter that is not on a preparation yet -- the chart's own weight or lab (HIS-055).</summary>
    public static bool IsFresh(DateTimeOffset? measuredAt, DateTimeOffset asOf, TimeSpan maximumAge) =>
        measuredAt is { } measured && asOf - measured <= maximumAge;
}
