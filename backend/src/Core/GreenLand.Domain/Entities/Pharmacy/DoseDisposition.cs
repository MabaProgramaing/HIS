using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What pharmacy did about a dose that was prepared and then not given (spec §25; HIS-094).
///
/// <see cref="Outstanding"/> is the honest default and the reason the worklist exists: a dose the
/// ward did not give has physically gone somewhere, and until somebody says where, the pharmacy's
/// dispensed quantity and the ward's drawer disagree.
/// </summary>
public enum DoseDispositionAction
{
    /// <summary>Nobody has said what happened to it yet.</summary>
    Outstanding = 0,

    /// <summary>Came back to the pharmacy and went through the return path (HIS-093).</summary>
    Returned = 1,

    /// <summary>Destroyed on the ward, witnessed.</summary>
    Wasted = 2,

    /// <summary>The dispense itself was reversed (HIS-056): the stock never really left.</summary>
    Reversed = 3,

    /// <summary>
    /// Given after all, or the dose was rescheduled rather than lost. Recorded so the worklist can
    /// be cleared honestly rather than by ignoring the row.
    /// </summary>
    NoActionNeeded = 4,
}

/// <summary>
/// One administration event as pharmacy sees it, and what pharmacy did about it (spec §25, §27;
/// HIS-094).
///
/// Pharmacy does not write to the MAR — the EMR owns that. This is the other half: the ward said a
/// dose was held, refused or missed, and the medicine for it left the pharmacy. Without this row the
/// two records drift apart silently, which is exactly what §27 means by "BCMA failures should not
/// silently alter Pharmacy dispense records".
///
/// Keyed by the administration id, so replaying the same event changes nothing.
/// </summary>
public sealed class DoseDisposition : AuditableEntity
{
    /// <summary>The EMR administration this mirrors. Unique: the idempotency key for the inbox.</summary>
    public Guid MedicationAdministrationId { get; private set; }

    public Guid PharmacyOrderId { get; private set; }

    public Guid MedicationOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    public DateTimeOffset ScheduledAt { get; private set; }

    /// <summary>What the ward recorded. Re-read on every event, because a dose can be given late.</summary>
    public MedicationAdministrationStatus AdministrationStatus { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public DoseDispositionAction Action { get; private set; }

    public DateTimeOffset? ActionAt { get; private set; }

    public Guid? ActionByUserId { get; private set; }

    /// <summary>The return this dose went back on, where it did (HIS-093).</summary>
    public Guid? PharmacyReturnId { get; private set; }

    public Guid? ReasonItemId { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>
    /// A dose the ward did not give and pharmacy has not accounted for. What the worklist is made of.
    /// </summary>
    public bool NeedsReconciliation =>
        DoseReconciliation.WasNotGiven(AdministrationStatus) && Action is DoseDispositionAction.Outstanding;

    private DoseDisposition()
    {
    }

    public static DoseDisposition Record(
        Guid medicationAdministrationId,
        Guid pharmacyOrderId,
        Guid medicationOrderId,
        Guid patientId,
        DateTimeOffset scheduledAt,
        MedicationAdministrationStatus status,
        DateTimeOffset recordedAt)
    {
        if (medicationAdministrationId == Guid.Empty)
            throw new ArgumentException("An administration is required.", nameof(medicationAdministrationId));

        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        return new DoseDisposition
        {
            MedicationAdministrationId = medicationAdministrationId,
            PharmacyOrderId = pharmacyOrderId,
            MedicationOrderId = medicationOrderId,
            PatientId = patientId,
            ScheduledAt = scheduledAt,
            AdministrationStatus = status,
            RecordedAt = recordedAt,
            Action = DoseDispositionAction.Outstanding,
        };
    }

    /// <summary>
    /// The ward changed its mind — a held dose given late, a missed one recorded properly. The row
    /// follows the MAR rather than arguing with it; pharmacy's own action, once taken, stands.
    /// </summary>
    public void UpdateStatus(MedicationAdministrationStatus status, DateTimeOffset recordedAt)
    {
        AdministrationStatus = status;
        RecordedAt = recordedAt;

        // A dose that turned out to be given needs nothing from pharmacy, and saying so clears it
        // from the worklist without pretending somebody made a decision about it.
        if (!DoseReconciliation.WasNotGiven(status) && Action is DoseDispositionAction.Outstanding)
            Action = DoseDispositionAction.NoActionNeeded;
    }

    public void RecordAction(
        DoseDispositionAction action,
        DateTimeOffset at,
        Guid byUserId,
        Guid? pharmacyReturnId = null,
        Guid? reasonItemId = null,
        string? notes = null)
    {
        if (action is DoseDispositionAction.Outstanding)
            throw new ArgumentException("Outstanding is where a dose starts, not something anybody decides.", nameof(action));

        if (byUserId == Guid.Empty)
            throw new ArgumentException("An acting user is required.", nameof(byUserId));

        if (action is DoseDispositionAction.Returned && pharmacyReturnId is null)
        {
            throw new ArgumentException(
                "A returned dose names the return it came back on -- that is what links it to the stock movement.",
                nameof(pharmacyReturnId));
        }

        Action = action;
        ActionAt = at;
        ActionByUserId = byUserId;
        PharmacyReturnId = pharmacyReturnId;
        ReasonItemId = reasonItemId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

/// <summary>The dose-reconciliation rules (spec §25, §27; HIS-094), as pure functions.</summary>
public static class DoseReconciliation
{
    /// <summary>
    /// How many refusals or misses on one order before a pharmacist should look at it. Three is a
    /// pattern rather than an accident; a hospital sets its own in configuration.
    /// </summary>
    public const int BuiltInReviewThreshold = 3;

    /// <summary>
    /// Whether the ward did not give this dose. Delayed is deliberately not included: a late dose is
    /// still going to be given, and putting it on the worklist would fill the list with doses that
    /// resolve themselves.
    /// </summary>
    public static bool WasNotGiven(MedicationAdministrationStatus status) => status is
        MedicationAdministrationStatus.NotGiven
        or MedicationAdministrationStatus.Held
        or MedicationAdministrationStatus.Refused
        or MedicationAdministrationStatus.Missed;

    /// <summary>
    /// Whether a dose is late enough to be worth chasing. A dose is not "missed" the minute its
    /// scheduled time passes — wards give medicines in a round, and a worklist that says otherwise is
    /// a worklist nobody opens.
    /// </summary>
    public static bool IsPastScheduleWindow(DateTimeOffset scheduledAt, DateTimeOffset now, int windowMinutes) =>
        now >= scheduledAt.AddMinutes(windowMinutes);

    /// <summary>
    /// Whether a pattern of refusals and misses on one order is worth a pharmacist's attention
    /// (spec §27). Counted per order rather than per patient: "this patient refuses things" is a
    /// conversation, "this order has been refused three times" is a prescribing question.
    /// </summary>
    public static bool ShouldRaiseReview(int refusedOrMissedCount, int threshold) =>
        threshold > 0 && refusedOrMissedCount >= threshold;
}
