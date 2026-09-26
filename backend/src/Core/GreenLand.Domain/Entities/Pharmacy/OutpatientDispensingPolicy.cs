using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The rules an outpatient prescription is filled under (spec §13; HIS-083). One row per facility or
/// one enterprise default (no facility); the resolver takes the facility's row when it exists, the
/// enterprise row next, and <see cref="BuiltIn"/> when there is none at all -- the same three steps
/// as every other pharmacy policy.
///
/// The two numbers that matter are here rather than in code because they are local decisions: how
/// much of the previous supply must have been used before the next fill is reasonable, and how far
/// back to look for the same medicine going out somewhere else. A hospital with one outpatient
/// window and one with nine want different answers.
/// </summary>
public sealed class OutpatientDispensingPolicy : AuditableEntity
{
    /// <summary>
    /// A refill is reasonable once this share of the previous days' supply has elapsed. 80 % is the
    /// common starting point: it lets a patient collect a few days early without letting them
    /// accumulate a second month's supply every month.
    /// </summary>
    public const int DefaultRefillTolerancePercent = 80;

    /// <summary>How far back a duplicate dispense of the same medicine counts as a duplicate.</summary>
    public const int DefaultDuplicateWindowDays = 7;

    public const int DefaultValidityDays = 180;

    public const int DefaultMaxRefills = 11;

    /// <summary>What the rules are when nobody has configured anything.</summary>
    public static (int TolerancePercent, int DuplicateWindowDays, int ValidityDays, int MaxRefills, bool AllowOverride, bool AllowExternalEntry) BuiltIn =>
        (DefaultRefillTolerancePercent, DefaultDuplicateWindowDays, DefaultValidityDays, DefaultMaxRefills, true, false);

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public int RefillTolerancePercent { get; private set; }

    public int DuplicateWindowDays { get; private set; }

    /// <summary>How long a prescription is valid when the prescriber names no end date.</summary>
    public int DefaultValidityDaysValue { get; private set; }

    /// <summary>The most refills a prescription may carry here, whatever was written on it.</summary>
    public int MaxRefills { get; private set; }

    /// <summary>
    /// Whether a pharmacist may fill past a refill-too-soon or duplicate refusal with a coded
    /// reason. Some jurisdictions allow the judgement; some do not, and there the block is absolute.
    /// </summary>
    public bool AllowPharmacistOverride { get; private set; }

    /// <summary>
    /// Whether a paper prescription written outside this hospital may be entered here at all
    /// (spec §13 "external prescription entry where legally/policy allowed"). Off by default: this
    /// is a legal question, not a convenience, and the safe default is the one that needs a decision
    /// to turn on.
    /// </summary>
    public bool AllowExternalPrescriptionEntry { get; private set; }

    public bool IsActive { get; private set; }

    private OutpatientDispensingPolicy()
    {
    }

    public static OutpatientDispensingPolicy Create(
        Guid? facilityId,
        int refillTolerancePercent,
        int duplicateWindowDays,
        int defaultValidityDays,
        int maxRefills,
        bool allowPharmacistOverride,
        bool allowExternalPrescriptionEntry)
    {
        var policy = new OutpatientDispensingPolicy { FacilityId = facilityId, IsActive = true };

        policy.Update(
            refillTolerancePercent, duplicateWindowDays, defaultValidityDays, maxRefills,
            allowPharmacistOverride, allowExternalPrescriptionEntry);

        return policy;
    }

    public void Update(
        int refillTolerancePercent,
        int duplicateWindowDays,
        int defaultValidityDays,
        int maxRefills,
        bool allowPharmacistOverride,
        bool allowExternalPrescriptionEntry)
    {
        if (refillTolerancePercent is < 1 or > 100)
            throw new ArgumentException("The refill tolerance is a percentage between 1 and 100.", nameof(refillTolerancePercent));

        if (duplicateWindowDays is < 0 or > 365)
            throw new ArgumentException("The duplicate window is between 0 and 365 days.", nameof(duplicateWindowDays));

        if (defaultValidityDays is < 1 or > 365 * 2)
            throw new ArgumentException("The default validity is between 1 day and two years.", nameof(defaultValidityDays));

        if (maxRefills is < 0 or > 60)
            throw new ArgumentException("The refill ceiling is between 0 and 60.", nameof(maxRefills));

        RefillTolerancePercent = refillTolerancePercent;
        DuplicateWindowDays = duplicateWindowDays;
        DefaultValidityDaysValue = defaultValidityDays;
        MaxRefills = maxRefills;
        AllowPharmacistOverride = allowPharmacistOverride;
        AllowExternalPrescriptionEntry = allowExternalPrescriptionEntry;
    }

    public void Deactivate() => IsActive = false;
}
