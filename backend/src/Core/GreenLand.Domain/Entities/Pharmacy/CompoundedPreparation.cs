using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A physical preparation that was actually made (spec §33, §34).
///
/// "Made" and "released" are deliberately different states. A preparation passes an independent check
/// by a second pharmacist before it may be dispensed, and the checker can never be the preparer — a
/// self-check on an IV admixture is not a check.
///
/// The batch number and the beyond-use date live here rather than on the formula, because they belong
/// to this physical unit: the label, the barcode and any later recall all point at this row.
/// </summary>
public sealed class CompoundedPreparation : AuditableEntity
{
    public string BatchNumber { get; private set; } = null!;

    public Guid CompoundingOrderId { get; private set; }

    /// <summary>The exact recipe used, pinned so it cannot drift after the fact.</summary>
    public Guid CompoundingFormulaVersionId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public Guid? PatientId { get; private set; }

    public PreparationStatus Status { get; private set; }

    public Guid PreparedByUserId { get; private set; }

    public DateTimeOffset PreparedAt { get; private set; }

    /// <summary>How much was actually produced, in the formula's yield unit.</summary>
    public decimal ActualYield { get; private set; }

    /// <summary>Actual minus expected. Recorded whether or not it is inside tolerance (spec §33).</summary>
    public decimal YieldVariance { get; private set; }

    /// <summary>The second pharmacist. Distinct from <see cref="PreparedByUserId"/> by construction.</summary>
    public Guid? CheckedByUserId { get; private set; }

    public DateTimeOffset? CheckedAt { get; private set; }

    /// <summary>Beyond-use date computed from the version's stability rule at preparation time (spec §34).</summary>
    public DateTimeOffset? BeyondUseDate { get; private set; }

    /// <summary>The work area or hood used, for a sterile or hazardous preparation (spec §34, §35).</summary>
    public string? WorkAreaReference { get; private set; }

    /// <summary>
    /// The monitored clean-room area this batch was compounded in (spec §34). Structured, because the
    /// environmental release gate and the excursion sweep both ask "which area", and a free-text
    /// reference cannot answer that: "ISO5 Hood A", "Hood A" and "hood a" are the same hood to a
    /// pharmacist and three different rooms to a query.
    ///
    /// <para>
    /// Nullable, and <see cref="WorkAreaReference"/> stays: a non-sterile preparation made on an open
    /// bench has no monitored area, and batches recorded before monitoring existed keep the note
    /// somebody actually wrote rather than being assigned an area nobody chose.
    /// </para>
    /// </summary>
    public Guid? CleanRoomWorkAreaId { get; private set; }

    /// <summary>
    /// Nutrition values calculated for this batch from the governed component profiles (spec §36),
    /// snapshotted so the batch record stays readable after the configuration moves on. Null when the
    /// preparation is not a nutrition compound or the configuration could not supply them.
    /// </summary>
    public decimal? TotalVolumeMl { get; private set; }

    public decimal? TotalKilocalories { get; private set; }

    public decimal? OsmolarityMOsmPerL { get; private set; }

    /// <summary>Coded reason, required when a preparation is rejected, quarantined or destroyed.</summary>
    public Guid? RejectionReasonItemId { get; private set; }

    public string? RejectionNotes { get; private set; }

    public string? Notes { get; private set; }

    private CompoundedPreparation()
    {
    }

    public static CompoundedPreparation Create(
        string batchNumber,
        Guid compoundingOrderId,
        Guid compoundingFormulaVersionId,
        Guid pharmacyLocationId,
        Guid preparedByUserId,
        DateTimeOffset preparedAt,
        decimal actualYield,
        decimal expectedYield,
        Guid? patientId = null,
        int? beyondUseHours = null,
        string? workAreaReference = null,
        Guid? cleanRoomWorkAreaId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("A batch number is required.", nameof(batchNumber));

        if (compoundingOrderId == Guid.Empty)
            throw new ArgumentException("A compounding order is required.", nameof(compoundingOrderId));

        if (compoundingFormulaVersionId == Guid.Empty)
            throw new ArgumentException("A formula version is required.", nameof(compoundingFormulaVersionId));

        if (preparedByUserId == Guid.Empty)
            throw new ArgumentException("A preparer is required.", nameof(preparedByUserId));

        if (actualYield <= 0)
            throw new ArgumentException("Actual yield must be greater than zero.", nameof(actualYield));

        return new CompoundedPreparation
        {
            BatchNumber = batchNumber.Trim(),
            CompoundingOrderId = compoundingOrderId,
            CompoundingFormulaVersionId = compoundingFormulaVersionId,
            PharmacyLocationId = pharmacyLocationId,
            PatientId = patientId,
            PreparedByUserId = preparedByUserId,
            PreparedAt = preparedAt,
            ActualYield = actualYield,
            YieldVariance = actualYield - expectedYield,
            BeyondUseDate = beyondUseHours is { } hours ? preparedAt.AddHours(hours) : null,
            WorkAreaReference = Trimmed(workAreaReference),
            CleanRoomWorkAreaId = cleanRoomWorkAreaId,
            Notes = Trimmed(notes),
            Status = PreparationStatus.AwaitingCheck,
        };
    }

    /// <summary>
    /// Records what the governed nutrition configuration calculated for this batch (spec §36). Kept
    /// separate from creation because the calculation reads configuration the entity cannot see.
    /// </summary>
    public void RecordNutritionTotals(decimal? totalVolumeMl, decimal? totalKilocalories, decimal? osmolarityMOsmPerL)
    {
        if (totalVolumeMl is < 0 || totalKilocalories is < 0 || osmolarityMOsmPerL is < 0)
            throw new ArgumentException("Calculated nutrition totals cannot be negative.", nameof(totalVolumeMl));

        TotalVolumeMl = totalVolumeMl;
        TotalKilocalories = totalKilocalories;
        OsmolarityMOsmPerL = osmolarityMOsmPerL;
    }

    /// <summary>
    /// The independent final verification (spec §34). Refuses a self-check outright: the second pair
    /// of eyes is the control, and a preparation checked by its own preparer has not been checked.
    /// </summary>
    public void Release(Guid checkedByUserId, DateTimeOffset checkedAt)
    {
        if (Status is not PreparationStatus.AwaitingCheck)
            throw new InvalidOperationException($"A preparation in status '{Status}' cannot be released.");

        if (checkedByUserId == Guid.Empty)
            throw new ArgumentException("A checking pharmacist is required.", nameof(checkedByUserId));

        if (checkedByUserId == PreparedByUserId)
            throw new ArgumentException("An independent check must be performed by a second pharmacist.", nameof(checkedByUserId));

        Status = PreparationStatus.Released;
        CheckedByUserId = checkedByUserId;
        CheckedAt = checkedAt;
    }

    /// <summary>
    /// Fails the preparation at check. The record stays: a rejected batch is part of the quality
    /// history, and destroying the evidence is not an option (spec §33).
    /// </summary>
    public void Reject(Guid checkedByUserId, DateTimeOffset checkedAt, Guid reasonItemId, string? notes)
    {
        if (Status is not PreparationStatus.AwaitingCheck)
            throw new InvalidOperationException($"A preparation in status '{Status}' cannot be rejected.");

        if (checkedByUserId == PreparedByUserId)
            throw new ArgumentException("An independent check must be performed by a second pharmacist.", nameof(checkedByUserId));

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("A coded rejection reason is required.", nameof(reasonItemId));

        Status = PreparationStatus.Rejected;
        CheckedByUserId = checkedByUserId;
        CheckedAt = checkedAt;
        RejectionReasonItemId = reasonItemId;
        RejectionNotes = Trimmed(notes);
    }

    /// <summary>Holds a preparation whose acceptability is not yet decided (spec §34 quarantine path).</summary>
    public void Quarantine(Guid reasonItemId, string? notes)
    {
        if (Status is PreparationStatus.Destroyed)
            throw new InvalidOperationException("A destroyed preparation cannot be quarantined.");

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("A coded reason is required.", nameof(reasonItemId));

        Status = PreparationStatus.Quarantined;
        RejectionReasonItemId = reasonItemId;
        RejectionNotes = Trimmed(notes);
    }

    /// <summary>Records destruction of a rejected or quarantined preparation.</summary>
    public void Destroy()
    {
        if (Status is not (PreparationStatus.Rejected or PreparationStatus.Quarantined))
            throw new InvalidOperationException($"A preparation in status '{Status}' cannot be destroyed. Reject or quarantine it first.");

        Status = PreparationStatus.Destroyed;
    }

    /// <summary>Only a released preparation that has not passed its beyond-use date may be dispensed (spec §34).</summary>
    public bool IsDispensableOn(DateTimeOffset asOf) =>
        Status is PreparationStatus.Released && (BeyondUseDate is not { } bud || bud >= asOf);

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
