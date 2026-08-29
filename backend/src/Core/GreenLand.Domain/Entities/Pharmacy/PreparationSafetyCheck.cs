using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One hazardous-handling checklist item on a compounding order (spec §35: PPE, work area and
/// containment "captured as checklist/status, not free-text-only").
///
/// The item itself is reference data, so a hospital can run the checklist its policy requires without
/// a code change; what is fixed is that each item has an attributed status rather than being a
/// sentence in a notes field nobody can query.
/// </summary>
public sealed class PreparationSafetyCheck : AuditableEntity
{
    public Guid CompoundingOrderId { get; private set; }

    /// <summary>The checklist item ("preparation-safety-check" catalog).</summary>
    public Guid SafetyCheckItemId { get; private set; }

    public SafetyCheckStatus Status { get; private set; }

    /// <summary>Whether the preparation may not proceed without this item answered.</summary>
    public bool IsMandatory { get; private set; }

    public Guid? ConfirmedByUserId { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public string? Notes { get; private set; }

    private PreparationSafetyCheck()
    {
    }

    public static PreparationSafetyCheck Create(Guid compoundingOrderId, Guid safetyCheckItemId, bool isMandatory)
    {
        if (compoundingOrderId == Guid.Empty)
            throw new ArgumentException("A compounding order is required.", nameof(compoundingOrderId));

        if (safetyCheckItemId == Guid.Empty)
            throw new ArgumentException("A checklist item is required.", nameof(safetyCheckItemId));

        return new PreparationSafetyCheck
        {
            CompoundingOrderId = compoundingOrderId,
            SafetyCheckItemId = safetyCheckItemId,
            IsMandatory = isMandatory,
            Status = SafetyCheckStatus.Pending,
        };
    }

    public void Answer(SafetyCheckStatus status, Guid answeredByUserId, DateTimeOffset answeredAt, string? notes)
    {
        if (status is SafetyCheckStatus.Pending)
            throw new ArgumentException("Answering a checklist item cannot leave it pending.", nameof(status));

        if (answeredByUserId == Guid.Empty)
            throw new ArgumentException("The person answering is required.", nameof(answeredByUserId));

        // "Not applicable" on a mandatory containment control is how a control gets skipped quietly;
        // it has to say why.
        if (status is SafetyCheckStatus.NotApplicable && IsMandatory && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("Marking a mandatory check not applicable requires a reason.", nameof(notes));

        Status = status;
        ConfirmedByUserId = answeredByUserId;
        ConfirmedAt = answeredAt;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public bool IsAnswered => Status is not SafetyCheckStatus.Pending;
}
