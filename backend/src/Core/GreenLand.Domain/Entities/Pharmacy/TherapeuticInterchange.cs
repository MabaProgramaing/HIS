using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A condition an approved interchange may only be applied under (spec §40).
///
/// <para>
/// Deliberately a small, closed set of things this system can actually <b>evaluate</b>. A condition
/// it could record but never check would read as a control and be none — the failure mode a
/// protocol table is most prone to.
/// </para>
/// </summary>
public enum InterchangeConditionType
{
    /// <summary>The patient must be at least this many years old.</summary>
    MinimumAgeYears = 1,

    /// <summary>The patient must be no older than this.</summary>
    MaximumAgeYears = 2,

    /// <summary>
    /// The alternative's route must match what was ordered. Swapping an intravenous order for an
    /// oral product is a different clinical decision from swapping the molecule.
    /// </summary>
    SameRouteOnly = 3,
}

/// <summary>
/// One condition on one approved interchange (spec §40).
///
/// <para>
/// Hangs off the <see cref="MedicationAlternative"/> row rather than off a parallel protocol
/// aggregate: an interchange is already a <see cref="MedicationAlternativeType.TherapeuticInterchange"/>
/// kind of recorded alternative, and a second table naming the same relationship is how two sources
/// of truth about one swap come to disagree.
/// </para>
/// </summary>
public sealed class InterchangeCondition : AuditableEntity
{
    public Guid MedicationAlternativeId { get; private set; }

    public InterchangeConditionType ConditionType { get; private set; }

    /// <summary>The bound, for the age conditions. Unused by <see cref="InterchangeConditionType.SameRouteOnly"/>.</summary>
    public int? NumericValue { get; private set; }

    public string? Notes { get; private set; }

    private InterchangeCondition()
    {
    }

    public static InterchangeCondition Create(
        Guid medicationAlternativeId, InterchangeConditionType conditionType, int? numericValue = null, string? notes = null)
    {
        if (medicationAlternativeId == Guid.Empty)
            throw new ArgumentException("A condition belongs to an approved interchange.", nameof(medicationAlternativeId));

        var needsNumber = conditionType is InterchangeConditionType.MinimumAgeYears or InterchangeConditionType.MaximumAgeYears;

        if (needsNumber && numericValue is null)
            throw new ArgumentException("An age condition needs the age it bounds.", nameof(numericValue));

        if (numericValue is < 0 or > 130)
            throw new ArgumentOutOfRangeException(nameof(numericValue), "An age bound is between 0 and 130 years.");

        return new InterchangeCondition
        {
            MedicationAlternativeId = medicationAlternativeId,
            ConditionType = conditionType,
            NumericValue = needsNumber ? numericValue : null,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>
    /// Whether this condition is satisfied. <paramref name="ageYears"/> and
    /// <paramref name="routesMatch"/> are supplied by the caller, which can see the patient and the
    /// order; null means the fact is not known, and an unknown fact does <b>not</b> satisfy a
    /// condition — a protocol whose age limit passes because nobody recorded a date of birth is
    /// worse than no protocol.
    /// </summary>
    public bool IsSatisfiedBy(int? ageYears, bool? routesMatch) =>
        ConditionType switch
        {
            InterchangeConditionType.MinimumAgeYears => ageYears is { } age && age >= NumericValue,
            InterchangeConditionType.MaximumAgeYears => ageYears is { } age && age <= NumericValue,
            InterchangeConditionType.SameRouteOnly => routesMatch is true,
            _ => false,
        };

    /// <summary>What to tell a pharmacist when it is not satisfied.</summary>
    public string Describe() =>
        ConditionType switch
        {
            InterchangeConditionType.MinimumAgeYears => $"the protocol applies from {NumericValue} years of age",
            InterchangeConditionType.MaximumAgeYears => $"the protocol applies up to {NumericValue} years of age",
            InterchangeConditionType.SameRouteOnly => "the protocol applies only when the route is unchanged",
            _ => "a protocol condition is not met",
        };
}

/// <summary>
/// What dose of the alternative corresponds to a dose of what was ordered (spec §40).
///
/// <para>
/// <b>Therapeutic interchange is not a like-for-like swap.</b> Pantoprazole 40 mg and omeprazole
/// 20 mg are the same decision clinically and different numbers on the label, so an interchange
/// without a dose mapping is an invitation to dispense the ordered number of the wrong molecule.
/// </para>
///
/// <para>
/// Explicit pairs rather than only a ratio, because real interchange tables are written as pairs and
/// the equivalences are rarely linear across the strength range. A ratio exists on the alternative
/// itself as the fallback, and an explicit pair beats it — the same "most specific wins" the
/// substitution rules already use.
/// </para>
/// </summary>
public sealed class InterchangeDoseMapping : AuditableEntity
{
    public Guid MedicationAlternativeId { get; private set; }

    public decimal OrderedDose { get; private set; }

    /// <summary>The unit the ordered dose is in ("dose-unit" catalog).</summary>
    public Guid OrderedDoseUnitItemId { get; private set; }

    public decimal AlternativeDose { get; private set; }

    public Guid AlternativeDoseUnitItemId { get; private set; }

    public string? Notes { get; private set; }

    private InterchangeDoseMapping()
    {
    }

    public static InterchangeDoseMapping Create(
        Guid medicationAlternativeId,
        decimal orderedDose,
        Guid orderedDoseUnitItemId,
        decimal alternativeDose,
        Guid alternativeDoseUnitItemId,
        string? notes = null)
    {
        if (medicationAlternativeId == Guid.Empty)
            throw new ArgumentException("A mapping belongs to an approved interchange.", nameof(medicationAlternativeId));

        if (orderedDose <= 0)
            throw new ArgumentException("An ordered dose must be greater than zero.", nameof(orderedDose));

        if (alternativeDose <= 0)
            throw new ArgumentException("An alternative dose must be greater than zero.", nameof(alternativeDose));

        if (orderedDoseUnitItemId == Guid.Empty || alternativeDoseUnitItemId == Guid.Empty)
            throw new ArgumentException("A dose without its unit is not a dose.", nameof(orderedDoseUnitItemId));

        return new InterchangeDoseMapping
        {
            MedicationAlternativeId = medicationAlternativeId,
            OrderedDose = orderedDose,
            OrderedDoseUnitItemId = orderedDoseUnitItemId,
            AlternativeDose = alternativeDose,
            AlternativeDoseUnitItemId = alternativeDoseUnitItemId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>True when this pair is the one written for the dose in hand.</summary>
    public bool Matches(decimal orderedDose, Guid? orderedDoseUnitItemId) =>
        OrderedDose == orderedDose
        && (orderedDoseUnitItemId is null || OrderedDoseUnitItemId == orderedDoseUnitItemId);
}

/// <summary>
/// What was ordered, what was given instead, and under whose authority (spec §40).
///
/// <para>
/// <b>Kept at concept level on purpose.</b> A dispense already records which product left the shelf;
/// what it could not say is that the molecule changed. "Ordered pantoprazole, dispensed omeprazole"
/// is the sentence a pharmacist, a prescriber and an auditor all need, and it is not derivable from
/// a product code.
/// </para>
/// </summary>
public sealed class InterchangeApplication : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    public Guid OrderedConceptId { get; private set; }

    public Guid DispensedConceptId { get; private set; }

    /// <summary>The approved relationship this was applied under.</summary>
    public Guid MedicationAlternativeId { get; private set; }

    public decimal? OrderedDose { get; private set; }

    public Guid? OrderedDoseUnitItemId { get; private set; }

    /// <summary>What the protocol says that becomes. Null when the protocol carries no mapping for it.</summary>
    public decimal? MappedDose { get; private set; }

    public Guid? MappedDoseUnitItemId { get; private set; }

    /// <summary>
    /// The explicit pair used, when one matched. Null means the alternative's fallback ratio did the
    /// work, or that no mapping applied — which the dose fields make visible either way.
    /// </summary>
    public Guid? InterchangeDoseMappingId { get; private set; }

    /// <summary>Coded reason for the interchange ("reason-medication-substitution" catalog).</summary>
    public Guid? ReasonItemId { get; private set; }

    /// <summary>
    /// The prescriber's agreement, when the hospital's rule required one. Points at HIS-097's row
    /// rather than duplicating it: there is one acknowledgement mechanism, and this is the same one.
    /// </summary>
    public Guid? SubstitutionAcknowledgementId { get; private set; }

    /// <summary>
    /// True when the interchange was applied despite a protocol condition not being met. The
    /// interchange is not refused for that — a pharmacist may have a reason the protocol's author did
    /// not foresee — but it is never silent.
    /// </summary>
    public bool WasOutsideProtocol { get; private set; }

    public string? OutsideProtocolReason { get; private set; }

    public Guid AppliedByUserId { get; private set; }

    public DateTimeOffset AppliedAt { get; private set; }

    private InterchangeApplication()
    {
    }

    public static InterchangeApplication Record(
        Guid pharmacyOrderId,
        Guid orderedConceptId,
        Guid dispensedConceptId,
        Guid medicationAlternativeId,
        Guid appliedByUserId,
        DateTimeOffset appliedAt,
        decimal? orderedDose = null,
        Guid? orderedDoseUnitItemId = null,
        decimal? mappedDose = null,
        Guid? mappedDoseUnitItemId = null,
        Guid? interchangeDoseMappingId = null,
        Guid? reasonItemId = null,
        Guid? substitutionAcknowledgementId = null,
        bool wasOutsideProtocol = false,
        string? outsideProtocolReason = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (orderedConceptId == dispensedConceptId)
            throw new ArgumentException("Dispensing what was ordered is not an interchange.", nameof(dispensedConceptId));

        if (appliedByUserId == Guid.Empty)
            throw new ArgumentException("An applying pharmacist is required.", nameof(appliedByUserId));

        // Going outside an approved protocol without saying why is the one thing this record exists
        // to make impossible.
        if (wasOutsideProtocol && string.IsNullOrWhiteSpace(outsideProtocolReason))
            throw new ArgumentException("An interchange outside the protocol has to say why.", nameof(outsideProtocolReason));

        return new InterchangeApplication
        {
            PharmacyOrderId = pharmacyOrderId,
            OrderedConceptId = orderedConceptId,
            DispensedConceptId = dispensedConceptId,
            MedicationAlternativeId = medicationAlternativeId,
            OrderedDose = orderedDose,
            OrderedDoseUnitItemId = orderedDoseUnitItemId,
            MappedDose = mappedDose,
            MappedDoseUnitItemId = mappedDoseUnitItemId,
            InterchangeDoseMappingId = interchangeDoseMappingId,
            ReasonItemId = reasonItemId,
            SubstitutionAcknowledgementId = substitutionAcknowledgementId,
            WasOutsideProtocol = wasOutsideProtocol,
            OutsideProtocolReason = string.IsNullOrWhiteSpace(outsideProtocolReason) ? null : outsideProtocolReason.Trim(),
            AppliedByUserId = appliedByUserId,
            AppliedAt = appliedAt,
        };
    }

    public void AttachAcknowledgement(Guid substitutionAcknowledgementId) =>
        SubstitutionAcknowledgementId = substitutionAcknowledgementId;
}
