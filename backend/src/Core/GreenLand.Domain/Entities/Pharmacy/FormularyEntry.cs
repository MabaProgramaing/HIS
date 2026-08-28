using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The hospital governance decision for one medication concept, effective-dated and versioned
/// (spec §6). Deliberately append-only: changing a status writes a <em>new</em> entry that supersedes
/// the current one, so the status that was in force when an earlier order was verified stays
/// readable forever rather than being overwritten (spec §6, §54).
/// </summary>
public sealed class FormularyEntry : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    public FormularyStatus Status { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>Set only when a later version supersedes this one, or when the decision is time-boxed.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    /// <summary>1 for the first decision; each supersession increments it.</summary>
    public int Version { get; private set; }

    public Guid? SupersedesEntryId { get; private set; }

    /// <summary>
    /// True when the medication may only be dispensed after an approval obtained through the shared
    /// workflow platform (spec §3.3, §6). Pharmacy stores the requirement; the platform owns who approves.
    /// </summary>
    public bool RequiresApproval { get; private set; }

    public DateOnly? ReviewDate { get; private set; }

    /// <summary>Committee minute / decision document reference (spec §6).</summary>
    public string? DecisionReference { get; private set; }

    /// <summary>Clinical rationale for the decision -- genuine narrative, kept alongside the structured status.</summary>
    public string? RationaleNotes { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateOnly? DecidedOn { get; private set; }

    private readonly List<FormularyRestriction> _restrictions = [];

    public IReadOnlyCollection<FormularyRestriction> Restrictions => _restrictions.AsReadOnly();

    private FormularyEntry()
    {
    }

    public static FormularyEntry Create(
        Guid medicationConceptId,
        FormularyStatus status,
        DateOnly effectiveFrom,
        bool requiresApproval = false,
        DateOnly? effectiveTo = null,
        DateOnly? reviewDate = null,
        string? decisionReference = null,
        string? rationaleNotes = null,
        Guid? decidedByUserId = null,
        DateOnly? decidedOn = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("The effective-to date cannot precede the effective-from date.", nameof(effectiveTo));

        return new FormularyEntry
        {
            MedicationConceptId = medicationConceptId,
            Status = status,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Version = 1,
            RequiresApproval = requiresApproval,
            ReviewDate = reviewDate,
            DecisionReference = Trimmed(decisionReference),
            RationaleNotes = Trimmed(rationaleNotes),
            DecidedByUserId = decidedByUserId,
            DecidedOn = decidedOn,
        };
    }

    /// <summary>
    /// Builds the next version of this decision and closes the current one the day before the new
    /// one takes effect. The caller persists both -- neither is mutated destructively.
    /// </summary>
    public FormularyEntry SupersedeWith(
        FormularyStatus status,
        DateOnly effectiveFrom,
        bool requiresApproval,
        DateOnly? reviewDate = null,
        string? decisionReference = null,
        string? rationaleNotes = null,
        Guid? decidedByUserId = null,
        DateOnly? decidedOn = null)
    {
        if (effectiveFrom <= EffectiveFrom)
            throw new InvalidOperationException("A superseding formulary decision must take effect after the one it replaces.");

        EffectiveTo = effectiveFrom.AddDays(-1);

        return new FormularyEntry
        {
            MedicationConceptId = MedicationConceptId,
            Status = status,
            EffectiveFrom = effectiveFrom,
            Version = Version + 1,
            SupersedesEntryId = Id,
            RequiresApproval = requiresApproval,
            ReviewDate = reviewDate,
            DecisionReference = Trimmed(decisionReference),
            RationaleNotes = Trimmed(rationaleNotes),
            DecidedByUserId = decidedByUserId,
            DecidedOn = decidedOn,
        };
    }

    /// <summary>
    /// Corrects the descriptive fields of a decision without changing what it decided. Status and
    /// effective dates are never edited in place -- those go through <see cref="SupersedeWith"/>.
    /// </summary>
    public void AmendDetails(DateOnly? reviewDate, string? decisionReference, string? rationaleNotes)
    {
        ReviewDate = reviewDate;
        DecisionReference = Trimmed(decisionReference);
        RationaleNotes = Trimmed(rationaleNotes);
    }

    public void ReplaceRestrictions(IEnumerable<FormularyRestriction> restrictions)
    {
        _restrictions.Clear();
        _restrictions.AddRange(restrictions);
    }

    public bool IsInForceOn(DateOnly onDate) =>
        onDate >= EffectiveFrom && (EffectiveTo is not { } to || onDate <= to);

    /// <summary>Whether an order for this medication may proceed without a governance approval on <paramref name="onDate"/>.</summary>
    public bool AllowsRoutineDispensingOn(DateOnly onDate) =>
        IsInForceOn(onDate) && !RequiresApproval && Status is FormularyStatus.Formulary;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
