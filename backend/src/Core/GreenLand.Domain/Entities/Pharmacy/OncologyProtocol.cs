using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a protocol's dose number is expressed per (spec §35).
///
/// <para>
/// This is the whole reason a band check can be written at all: "75" means nothing until something
/// says whether it is 75 mg flat, 75 mg per square metre of body surface, or 75 mg per kilogram.
/// </para>
/// </summary>
public enum OncologyDoseBasis
{
    /// <summary>A fixed amount, the same for every patient.</summary>
    FlatDose = 1,

    /// <summary>Per square metre of body surface area — the commonest chemotherapy basis.</summary>
    PerSquareMetre = 2,

    PerKilogram = 3,

    /// <summary>Carboplatin-style area-under-curve dosing. Recorded, and deliberately not evaluated — see <c>OncologyProtocolDoseBand</c>.</summary>
    AreaUnderCurve = 4,
}

/// <summary>
/// An approved treatment regimen (spec §35). The protocol is the stable identity — "our FOLFOX" —
/// and what it actually calls for lives in <see cref="OncologyProtocolVersion"/>, exactly as
/// <see cref="CompoundingFormula"/> and <see cref="CompoundingFormulaVersion"/> are split, so that
/// revising a regimen never rewrites the one a past course was given under.
/// </summary>
public sealed class OncologyProtocol : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Which cancers the regimen is approved for ("oncology-tumour-group" catalog).</summary>
    public Guid? TumourGroupItemId { get; private set; }

    /// <summary>Curative, adjuvant, palliative ("oncology-treatment-intent" catalog). Structured because a report asks it.</summary>
    public Guid? TreatmentIntentItemId { get; private set; }

    public bool IsActive { get; private set; }

    private OncologyProtocol()
    {
    }

    public static OncologyProtocol Create(
        string code,
        string nameEn,
        string? nameAr = null,
        Guid? tumourGroupItemId = null,
        Guid? treatmentIntentItemId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A protocol code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("An English name is required.", nameof(nameEn));

        return new OncologyProtocol
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            TumourGroupItemId = tumourGroupItemId,
            TreatmentIntentItemId = treatmentIntentItemId,
            IsActive = true,
        };
    }

    public void Update(string nameEn, string? nameAr, Guid? tumourGroupItemId, Guid? treatmentIntentItemId)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("An English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        TumourGroupItemId = tumourGroupItemId;
        TreatmentIntentItemId = treatmentIntentItemId;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// One immutable approved revision of a regimen (spec §35). Only a published version may be treated
/// under; once published nothing about its days or bands can change — a new version is created
/// instead. That is what lets a course given last year still explain the dose it used.
///
/// <para>
/// <b>"Cycle" here is not <c>FrequencyDefinition</c>'s cycle.</b> That one is a dosing pattern of days
/// on and days off within a single prescription. This one is an oncology treatment cycle — "cycle 3,
/// day 8" — a repetition of the whole regimen. The two are different clinical objects that happen to
/// share an English word, and neither should ever be resolved from the other.
/// </para>
/// </summary>
public sealed class OncologyProtocolVersion : AuditableEntity
{
    public Guid OncologyProtocolId { get; private set; }

    public int Version { get; private set; }

    public FormulaVersionStatus Status { get; private set; }

    /// <summary>How many days one cycle spans, including its rest days. A 21-day cycle treated on days 1 and 8 has a length of 21.</summary>
    public int CycleLengthDays { get; private set; }

    /// <summary>How many cycles the regimen plans, when it plans a fixed number. Null for "until progression".</summary>
    public int? NumberOfCycles { get; private set; }

    /// <summary>Where the regimen comes from — a guideline, a trial protocol, a tumour board decision. Genuine narrative.</summary>
    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    public Guid? PublishedByUserId { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset? RetiredAt { get; private set; }

    private readonly List<OncologyProtocolDay> _days = [];

    public IReadOnlyCollection<OncologyProtocolDay> Days => _days.AsReadOnly();

    private OncologyProtocolVersion()
    {
    }

    public static OncologyProtocolVersion CreateDraft(
        Guid oncologyProtocolId,
        int version,
        int cycleLengthDays,
        int? numberOfCycles = null,
        string? reference = null,
        string? notes = null)
    {
        if (oncologyProtocolId == Guid.Empty)
            throw new ArgumentException("A protocol is required.", nameof(oncologyProtocolId));

        if (version < 1)
            throw new ArgumentException("Version must be at least 1.", nameof(version));

        if (cycleLengthDays is < 1 or > 365)
            throw new ArgumentException("A cycle spans between one and 365 days.", nameof(cycleLengthDays));

        if (numberOfCycles is < 1)
            throw new ArgumentException("A regimen that plans cycles plans at least one.", nameof(numberOfCycles));

        return new OncologyProtocolVersion
        {
            OncologyProtocolId = oncologyProtocolId,
            Version = version,
            Status = FormulaVersionStatus.Draft,
            CycleLengthDays = cycleLengthDays,
            NumberOfCycles = numberOfCycles,
            Reference = Trimmed(reference),
            Notes = Trimmed(notes),
        };
    }

    /// <summary>Edits the regimen. Refused once published — that is what publishing is for.</summary>
    public void UpdateDraft(int cycleLengthDays, int? numberOfCycles, string? reference, string? notes)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' protocol version is immutable. Create a new version instead.");

        if (cycleLengthDays is < 1 or > 365)
            throw new ArgumentException("A cycle spans between one and 365 days.", nameof(cycleLengthDays));

        CycleLengthDays = cycleLengthDays;
        NumberOfCycles = numberOfCycles;
        Reference = Trimmed(reference);
        Notes = Trimmed(notes);
    }

    /// <summary>
    /// Approves the version for treatment. <paramref name="hasDays"/> is supplied by the application
    /// layer, which holds them: a regimen with no treatment days is not a regimen.
    /// </summary>
    public void Publish(Guid publishedByUserId, DateTimeOffset publishedAt, bool hasDays)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' protocol version cannot be published.");

        if (!hasDays)
            throw new InvalidOperationException("A protocol version cannot be published without treatment days.");

        Status = FormulaVersionStatus.Published;
        PublishedByUserId = publishedByUserId;
        PublishedAt = publishedAt;
    }

    /// <summary>Withdraws the version. Never deleted: courses given under it still have to explain themselves.</summary>
    public void Retire(DateTimeOffset retiredAt)
    {
        if (Status is not FormulaVersionStatus.Published)
            throw new InvalidOperationException($"A '{Status}' protocol version cannot be retired.");

        Status = FormulaVersionStatus.Retired;
        RetiredAt = retiredAt;
    }

    public bool IsTreatable => Status is FormulaVersionStatus.Published;

    /// <summary>True when the day number falls inside this version's cycle.</summary>
    public bool ContainsDay(int dayNumber) => dayNumber >= 1 && dayNumber <= CycleLengthDays;

    public OncologyProtocolDay AddDay(int dayNumber, string? description = null)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' protocol version is immutable. Create a new version instead.");

        if (!ContainsDay(dayNumber))
            throw new ArgumentException($"Day {dayNumber} falls outside a {CycleLengthDays}-day cycle.", nameof(dayNumber));

        if (_days.Any(d => d.DayNumber == dayNumber))
            throw new ArgumentException($"Day {dayNumber} is already in this version.", nameof(dayNumber));

        var day = OncologyProtocolDay.Create(Id, dayNumber, description);
        _days.Add(day);

        return day;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>One treated day of a cycle, and what the regimen calls for on it (spec §35).</summary>
public sealed class OncologyProtocolDay : AuditableEntity
{
    public Guid OncologyProtocolVersionId { get; private set; }

    /// <summary>1-based within the cycle. A 21-day cycle treated on days 1 and 8 has two of these.</summary>
    public int DayNumber { get; private set; }

    public string? Description { get; private set; }

    private readonly List<OncologyProtocolDoseBand> _bands = [];

    public IReadOnlyCollection<OncologyProtocolDoseBand> Bands => _bands.AsReadOnly();

    private OncologyProtocolDay()
    {
    }

    public static OncologyProtocolDay Create(Guid versionId, int dayNumber, string? description = null) =>
        new()
        {
            OncologyProtocolVersionId = versionId,
            DayNumber = dayNumber,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };

    public OncologyProtocolDoseBand AddBand(
        Guid medicationConceptId,
        OncologyDoseBasis basis,
        decimal plannedDose,
        decimal? minimumDose,
        decimal? maximumDose,
        Guid? doseUnitOfMeasureId = null,
        Guid? routeItemId = null)
    {
        if (_bands.Any(b => b.MedicationConceptId == medicationConceptId))
            throw new ArgumentException("That medication already has a band on this day.", nameof(medicationConceptId));

        var band = OncologyProtocolDoseBand.Create(
            Id, medicationConceptId, basis, plannedDose, minimumDose, maximumDose, doseUnitOfMeasureId, routeItemId);

        _bands.Add(band);

        return band;
    }
}

/// <summary>
/// One drug's approved dose range on one day of a regimen (spec §35).
///
/// <para>
/// <b>The band is a range to judge against, never a dose to calculate.</b> The system does not work
/// out what a patient should receive — <see cref="PreparationClinicalContext"/> says outright that
/// dose formulas are clinical policy and the governed BSA arrives with its formula named. What
/// happens here is the other direction: a dose somebody has already ordered is compared to what the
/// approved regimen allows, and anything outside it is surfaced rather than silently corrected.
/// </para>
/// </summary>
public sealed class OncologyProtocolDoseBand : AuditableEntity
{
    public Guid OncologyProtocolDayId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public OncologyDoseBasis Basis { get; private set; }

    /// <summary>What the regimen calls for, in the basis's units. Shown to the pharmacist; not written anywhere as an order.</summary>
    public decimal PlannedDose { get; private set; }

    /// <summary>Floor of the acceptable range. Null means the regimen sets no floor — a reduced dose is a clinical decision.</summary>
    public decimal? MinimumDose { get; private set; }

    /// <summary>Ceiling of the acceptable range. Null means no ceiling, which for a cytotoxic is unusual and deliberate.</summary>
    public decimal? MaximumDose { get; private set; }

    /// <summary>The unit the numbers are in, before the basis is applied — mg in "mg/m²".</summary>
    public Guid? DoseUnitOfMeasureId { get; private set; }

    /// <summary>Route the regimen specifies ("route" catalog).</summary>
    public Guid? RouteItemId { get; private set; }

    private OncologyProtocolDoseBand()
    {
    }

    public static OncologyProtocolDoseBand Create(
        Guid dayId,
        Guid medicationConceptId,
        OncologyDoseBasis basis,
        decimal plannedDose,
        decimal? minimumDose,
        decimal? maximumDose,
        Guid? doseUnitOfMeasureId = null,
        Guid? routeItemId = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A band names the medication it bounds.", nameof(medicationConceptId));

        if (plannedDose <= 0)
            throw new ArgumentException("A planned dose must be greater than zero.", nameof(plannedDose));

        if (minimumDose is < 0)
            throw new ArgumentException("A minimum dose cannot be negative.", nameof(minimumDose));

        if (minimumDose is { } low && maximumDose is { } high && low > high)
            throw new ArgumentException("A band's minimum cannot exceed its maximum.", nameof(minimumDose));

        return new OncologyProtocolDoseBand
        {
            OncologyProtocolDayId = dayId,
            MedicationConceptId = medicationConceptId,
            Basis = basis,
            PlannedDose = plannedDose,
            MinimumDose = minimumDose,
            MaximumDose = maximumDose,
            DoseUnitOfMeasureId = doseUnitOfMeasureId,
            RouteItemId = routeItemId,
        };
    }

    /// <summary>
    /// The multiplier this basis needs from the patient's recorded parameters, or null when the
    /// parameter it needs is not there. <b>Nothing is computed here</b> — the body surface area comes
    /// from the governed catalog formula that produced it, and this only scales an approved range by
    /// a number a pharmacist has already verified.
    /// </summary>
    public decimal? ScaleFor(decimal? bodySurfaceAreaM2, decimal? weightKg) =>
        Basis switch
        {
            OncologyDoseBasis.FlatDose => 1m,
            OncologyDoseBasis.PerSquareMetre => bodySurfaceAreaM2,
            OncologyDoseBasis.PerKilogram => weightKg,

            // AUC dosing needs renal function and a Calvert-style formula, which is exactly the kind
            // of dose calculation §35 reserves for governed clinical leadership. The band is recorded
            // so the protocol reads correctly; judging it is left to the pharmacist.
            _ => null,
        };
}

/// <summary>How an ordered dose compared to the regimen's band for that cycle and day (spec §35).</summary>
public enum OncologyDoseVerdict
{
    /// <summary>Inside the approved range.</summary>
    WithinBand = 1,

    BelowBand = 2,

    AboveBand = 3,

    /// <summary>The regimen calls for nothing of this drug on this day — an extra drug, or the wrong day.</summary>
    NoBandForThisDay = 4,

    /// <summary>
    /// A band exists and could not be judged: the patient parameter its basis needs is missing, its
    /// unit differs from the order's, or the basis is one this system deliberately does not evaluate.
    /// Reported rather than passed, because a check nobody can see fail is not a check.
    /// </summary>
    CannotEvaluate = 5,
}

/// <summary>
/// One drug's dose on one compounding order, judged against the regimen (spec §35).
///
/// <para>
/// A verdict outside the band does not refuse the order. Reducing a cytotoxic for toxicity, or
/// exceeding a band for a documented reason, is ordinary oncology practice — what it may not be is
/// <em>silent</em>. An off-protocol dose carries a coded reason and a second pharmacist's check, and
/// until both are there the preparation cannot be released.
/// </para>
/// </summary>
public sealed class OncologyDoseBandCheck : AuditableEntity
{
    public Guid CompoundingOrderId { get; private set; }

    /// <summary>Null when the regimen had nothing for this drug on this day.</summary>
    public Guid? OncologyProtocolDoseBandId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    /// <summary>What the order actually puts in the bag, scaled from the formula to the batch size.</summary>
    public decimal OrderedDose { get; private set; }

    public Guid? DoseUnitOfMeasureId { get; private set; }

    /// <summary>The band's floor after the basis was applied, snapshotted so the record reads without recomputing.</summary>
    public decimal? AllowedMinimum { get; private set; }

    public decimal? AllowedMaximum { get; private set; }

    public OncologyDoseVerdict Verdict { get; private set; }

    public DateTimeOffset EvaluatedAt { get; private set; }

    /// <summary>Why a verdict could not be reached. Narrative, and only set for <see cref="OncologyDoseVerdict.CannotEvaluate"/>.</summary>
    public string? Explanation { get; private set; }

    /// <summary>The coded clinical reason for going off protocol ("oncology-dose-deviation" catalog).</summary>
    public Guid? OverrideReasonItemId { get; private set; }

    public Guid? OverriddenByUserId { get; private set; }

    public DateTimeOffset? OverriddenAt { get; private set; }

    public string? OverrideNotes { get; private set; }

    /// <summary>The second pharmacist. Distinct from <see cref="OverriddenByUserId"/> by construction.</summary>
    public Guid? SecondCheckByUserId { get; private set; }

    public DateTimeOffset? SecondCheckAt { get; private set; }

    private OncologyDoseBandCheck()
    {
    }

    public static OncologyDoseBandCheck Record(
        Guid compoundingOrderId,
        Guid medicationConceptId,
        decimal orderedDose,
        OncologyDoseVerdict verdict,
        DateTimeOffset evaluatedAt,
        Guid? doseBandId = null,
        Guid? doseUnitOfMeasureId = null,
        decimal? allowedMinimum = null,
        decimal? allowedMaximum = null,
        string? explanation = null)
    {
        if (compoundingOrderId == Guid.Empty)
            throw new ArgumentException("A compounding order is required.", nameof(compoundingOrderId));

        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication is required.", nameof(medicationConceptId));

        return new OncologyDoseBandCheck
        {
            CompoundingOrderId = compoundingOrderId,
            OncologyProtocolDoseBandId = doseBandId,
            MedicationConceptId = medicationConceptId,
            OrderedDose = orderedDose,
            DoseUnitOfMeasureId = doseUnitOfMeasureId,
            AllowedMinimum = allowedMinimum,
            AllowedMaximum = allowedMaximum,
            Verdict = verdict,
            EvaluatedAt = evaluatedAt,
            Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim(),
        };
    }

    /// <summary>A dose the regimen does not account for, whichever way it misses.</summary>
    public bool IsOffProtocol =>
        Verdict is OncologyDoseVerdict.BelowBand or OncologyDoseVerdict.AboveBand or OncologyDoseVerdict.NoBandForThisDay;

    public bool HasReason => OverrideReasonItemId is not null;

    public bool HasSecondCheck => SecondCheckByUserId is not null;

    /// <summary>
    /// Whether this check is finished with. A dose inside the band needs nothing; one outside needs
    /// both the coded reason and the second pharmacist. <see cref="OncologyDoseVerdict.CannotEvaluate"/>
    /// is deliberately not blocking: the regimen did not say the dose was wrong, it said this system
    /// could not tell, and refusing every unevaluable dose would make the protocol library unusable
    /// for AUC regimens.
    /// </summary>
    public bool IsResolved => !IsOffProtocol || (HasReason && HasSecondCheck);

    /// <summary>Records the prescriber's or pharmacist's reason for the deviation.</summary>
    public void RecordReason(Guid reasonItemId, Guid byUserId, DateTimeOffset at, string? notes)
    {
        if (!IsOffProtocol)
            throw new InvalidOperationException("A dose inside the regimen's band does not need a deviation reason.");

        if (reasonItemId == Guid.Empty)
            throw new ArgumentException("A coded deviation reason is required.", nameof(reasonItemId));

        if (byUserId == Guid.Empty)
            throw new ArgumentException("The deviation must be attributed.", nameof(byUserId));

        OverrideReasonItemId = reasonItemId;
        OverriddenByUserId = byUserId;
        OverriddenAt = at;
        OverrideNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        // A reason recorded after a second check invalidates it: the second pharmacist agreed with
        // the reason they read, not with whatever replaces it.
        SecondCheckByUserId = null;
        SecondCheckAt = null;
    }

    /// <summary>
    /// The second pharmacist's agreement. Refuses a self-check for the same reason the preparation
    /// release does: one person deciding a cytotoxic dose is off protocol and then confirming their
    /// own decision is not two checks.
    /// </summary>
    public void SecondCheck(Guid byUserId, DateTimeOffset at)
    {
        if (!IsOffProtocol)
            throw new InvalidOperationException("A dose inside the regimen's band does not need a second check.");

        if (!HasReason)
            throw new InvalidOperationException("The deviation reason has to be recorded before it can be checked.");

        if (byUserId == Guid.Empty)
            throw new ArgumentException("The second check must be attributed.", nameof(byUserId));

        if (byUserId == OverriddenByUserId)
            throw new ArgumentException("An independent check must be performed by a second pharmacist.", nameof(byUserId));

        SecondCheckByUserId = byUserId;
        SecondCheckAt = at;
    }
}
