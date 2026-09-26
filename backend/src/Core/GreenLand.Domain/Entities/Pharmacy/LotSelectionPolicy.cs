using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>How the lots of a medication are ordered when one is suggested for a dispense (spec §10).</summary>
public enum LotSelectionRule
{
    /// <summary>First expiry, first out -- the default for every medication.</summary>
    Fefo = 1,

    /// <summary>First in, first out: the lot received earliest, regardless of expiry -- for products whose expiry is nominal.</summary>
    Fifo = 2,

    /// <summary>No suggestion is dispensed implicitly; the pharmacist must name the lot (a dose banked to a patient, a matched batch).</summary>
    SpecificLotRequired = 3,
}

/// <summary>
/// The facility's rules for choosing a lot (spec §10; HIS-073): how much shelf life must remain
/// beyond the treatment, and whether a pharmacist may depart from the suggestion. One row per
/// facility, or one with no facility as the enterprise default; the resolver takes the facility's
/// row when it exists. A dispense that would leave the patient with an expired course is refused
/// unless the policy lets a pharmacist override it, with a coded reason.
/// </summary>
public sealed class LotSelectionPolicy : AuditableEntity
{
    public const int DefaultShelfLifeMarginDays = 7;

    /// <summary>Null = the enterprise default, used by every facility without its own row.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>Days of shelf life a lot must keep beyond the order's treatment duration.</summary>
    public int ShelfLifeMarginDays { get; private set; }

    /// <summary>May a pharmacist dispense an eligible lot other than the suggested one (with a reason)?</summary>
    public bool AllowLotOverride { get; private set; }

    /// <summary>May a pharmacist dispense a lot the shelf-life rule blocks (with a reason)? Never applies to quarantined, recalled, damaged or expired stock.</summary>
    public bool AllowShortShelfLifeOverride { get; private set; }

    public bool IsActive { get; private set; }

    private LotSelectionPolicy()
    {
    }

    public static LotSelectionPolicy Create(Guid? facilityId, int shelfLifeMarginDays, bool allowLotOverride, bool allowShortShelfLifeOverride)
    {
        var policy = new LotSelectionPolicy { FacilityId = facilityId, IsActive = true };
        policy.Update(shelfLifeMarginDays, allowLotOverride, allowShortShelfLifeOverride);
        return policy;
    }

    public void Update(int shelfLifeMarginDays, bool allowLotOverride, bool allowShortShelfLifeOverride)
    {
        if (shelfLifeMarginDays is < 0 or > 365)
            throw new ArgumentException("The shelf-life margin is between 0 and 365 days.", nameof(shelfLifeMarginDays));

        ShelfLifeMarginDays = shelfLifeMarginDays;
        AllowLotOverride = allowLotOverride;
        AllowShortShelfLifeOverride = allowShortShelfLifeOverride;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>The rule set that applies when no policy row exists at all: a week's margin, overrides allowed with a reason, no short-shelf-life override.</summary>
    public static (int ShelfLifeMarginDays, bool AllowLotOverride, bool AllowShortShelfLifeOverride) BuiltIn =>
        (DefaultShelfLifeMarginDays, true, false);
}
