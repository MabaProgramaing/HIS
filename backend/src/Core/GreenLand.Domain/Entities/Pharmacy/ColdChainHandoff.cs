using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a refrigerated medicine left the pharmacy in (spec §37). Structured rather than a note,
/// because "was it packed properly" is a question a complaint or a stability query asks months later.
/// </summary>
public enum ColdChainPackaging
{
    /// <summary>An insulated bag with a conditioned gel pack — the normal outpatient hand-off.</summary>
    InsulatedBagWithGelPack = 1,

    /// <summary>A validated shipper, for a long journey or a narrow-tolerance product.</summary>
    ValidatedShipper = 2,

    /// <summary>A cool box the patient brought, inspected and accepted by the pharmacist.</summary>
    PatientSuppliedCoolBox = 3,

    /// <summary>None: the journey is short enough that the product's own tolerance covers it, and that was a decision.</summary>
    NoneShortTransit = 4,
}

/// <summary>
/// The cold-chain hand-off for one dispense (spec §37): how it was packed, how long it had been out
/// of the fridge when it left, how long the patient has to get it home, and whether they were told.
///
/// This is the moment the hospital's control of the chain ends. If nobody records it, the honest
/// answer to "was the vaccine still good when the patient got home" is that nobody knows — so the
/// dispense of a refrigerated product to an outpatient is refused until this exists.
/// </summary>
public sealed class ColdChainHandoff : AuditableEntity
{
    public Guid DispenseId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public Guid PatientId { get; private set; }

    public ColdChainPackaging Packaging { get; private set; }

    /// <summary>Minutes the product had been out of refrigeration when it was handed over.</summary>
    public int MinutesOutOfStorage { get; private set; }

    /// <summary>The longest journey the product tolerates, from the medication's own rule.</summary>
    public int? MaxTransitMinutes { get; private set; }

    /// <summary>Did the pharmacist counsel the patient on storage and the journey? Required before hand-off.</summary>
    public bool CounselingProvided { get; private set; }

    public Guid HandedOverByUserId { get; private set; }

    public DateTimeOffset HandedOverAt { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>True when the product had already been out longer than its own tolerance allows.</summary>
    public bool ExceedsTransitAllowance => MaxTransitMinutes is { } max && MinutesOutOfStorage > max;

    private ColdChainHandoff()
    {
    }

    public static ColdChainHandoff Record(
        Guid dispenseId,
        Guid pharmacyLocationId,
        Guid patientId,
        ColdChainPackaging packaging,
        int minutesOutOfStorage,
        int? maxTransitMinutes,
        bool counselingProvided,
        Guid handedOverByUserId,
        DateTimeOffset handedOverAt,
        string? notes = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (!Enum.IsDefined(packaging))
            throw new ArgumentException("Unknown packaging.", nameof(packaging));

        if (minutesOutOfStorage is < 0 or > 1440)
            throw new ArgumentOutOfRangeException(nameof(minutesOutOfStorage), "Minutes out of storage is between 0 and 1440.");

        if (!counselingProvided)
            throw new InvalidOperationException("A cold-chain product cannot be handed over without counselling the patient.");

        if (handedOverByUserId == Guid.Empty)
            throw new ArgumentException("The person handing it over is required.", nameof(handedOverByUserId));

        return new ColdChainHandoff
        {
            DispenseId = dispenseId,
            PharmacyLocationId = pharmacyLocationId,
            PatientId = patientId,
            Packaging = packaging,
            MinutesOutOfStorage = minutesOutOfStorage,
            MaxTransitMinutes = maxTransitMinutes,
            CounselingProvided = counselingProvided,
            HandedOverByUserId = handedOverByUserId,
            HandedOverAt = handedOverAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }
}
