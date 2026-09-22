using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>How far a new inpatient order has got towards its first dose (spec §12; HIS-120).</summary>
public enum FirstDoseStage
{
    /// <summary>Verified by a pharmacist; nothing has been dispensed yet.</summary>
    AwaitingDispense = 1,

    /// <summary>Dispensed, but the medicine has not been signed for on the ward.</summary>
    AwaitingDelivery = 2,

    /// <summary>On the ward; the eMAR has no outcome for the first dose yet.</summary>
    AwaitingAdministration = 3,

    /// <summary>The first dose was given. The clock stops here.</summary>
    Administered = 4,

    /// <summary>
    /// The first dose will not be given and that is a decision, not a gap — the order was
    /// discontinued, or the ward recorded a coded not-given outcome. Closed without a breach.
    /// </summary>
    ClosedWithoutAdministration = 5,
}

/// <summary>
/// The first dose of a new inpatient order, tracked from verification until the ward gives it
/// (spec §12; HIS-120).
///
/// <para>
/// <b>This exists because nothing else notices silence.</b> HIS-094 reconciles doses <i>after</i> the
/// ward records an outcome — its whole inbox is driven by
/// <see cref="MedicationAdministrationRecordedDomainEvent"/>, which only fires when a nurse presses
/// something. A first dose that is verified, dispensed and then simply never given raises no event
/// at all, and reconciliation is blind to it. So this row is swept on a clock rather than woken by
/// one.
/// </para>
///
/// <para>
/// It is a <b>pharmacy-side</b> record keyed to the pharmacy order. Pharmacy does not write the MAR;
/// the EMR owns that, and this reads it.
/// </para>
///
/// <para>
/// The lifecycle is the repo's worklist shape (<see cref="PharmacyStockWorklistItem"/>): opened when
/// the condition first exists, re-evaluated by a sweep, and <b>resolved rather than deleted</b>, so
/// the row can still answer "how long did it take" and "was it late" months later.
/// </para>
/// </summary>
public sealed class FirstDoseTracking : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid? MedicationOrderId { get; private set; }

    /// <summary>The priority the SLA is read from. Copied at open: a STAT order downgraded later was still a STAT first dose.</summary>
    public OrderPriority Priority { get; private set; }

    public FirstDoseStage Stage { get; private set; }

    /// <summary>When the clock started — the moment a pharmacist verified the order and the ward could expect the medicine.</summary>
    public DateTimeOffset VerifiedAt { get; private set; }

    public DateTimeOffset? DispensedAt { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public DateTimeOffset? AdministeredAt { get; private set; }

    /// <summary>The eMAR row that closed this, when one did. Null when it closed for another reason.</summary>
    public Guid? MedicationAdministrationId { get; private set; }

    public DateTimeOffset LastEvaluatedAt { get; private set; }

    /// <summary>Set once, the first time the SLA is exceeded. Keeping it stops the sweep escalating the same order every five minutes.</summary>
    public DateTimeOffset? BreachedAt { get; private set; }

    /// <summary>Set once, when the breach was actually escalated. Separate from <see cref="BreachedAt"/> so "late" and "somebody was told" stay distinguishable.</summary>
    public DateTimeOffset? EscalatedAt { get; private set; }

    /// <summary>Why it closed, in words, when it closed without the dose being given.</summary>
    public string? ClosureReason { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public bool IsOpen => ResolvedAt is null;

    /// <summary>Minutes from verification to whichever end the row has reached. What "how long did it take" means.</summary>
    public int ElapsedMinutes(DateTimeOffset now) =>
        (int)((ResolvedAt ?? now) - VerifiedAt).TotalMinutes;

    private FirstDoseTracking()
    {
    }

    public static FirstDoseTracking Open(
        Guid pharmacyOrderId,
        Guid patientId,
        OrderPriority priority,
        DateTimeOffset verifiedAt,
        Guid? medicationOrderId = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A first-dose record belongs to a pharmacy order.", nameof(pharmacyOrderId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A first-dose record belongs to a patient.", nameof(patientId));

        return new FirstDoseTracking
        {
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            MedicationOrderId = medicationOrderId,
            Priority = priority,
            Stage = FirstDoseStage.AwaitingDispense,
            VerifiedAt = verifiedAt,
            LastEvaluatedAt = verifiedAt,
        };
    }

    /// <summary>
    /// Re-reads where the order has got to. Stages only ever move forward: a second dispense after
    /// the first dose was given does not reopen the question this row is asking.
    /// </summary>
    public void Advance(
        DateTimeOffset now,
        DateTimeOffset? dispensedAt,
        DateTimeOffset? deliveredAt,
        DateTimeOffset? administeredAt,
        Guid? medicationAdministrationId = null)
    {
        LastEvaluatedAt = now;

        if (Stage is FirstDoseStage.Administered or FirstDoseStage.ClosedWithoutAdministration)
            return;

        DispensedAt ??= dispensedAt;
        DeliveredAt ??= deliveredAt;

        if (administeredAt is { } given)
        {
            AdministeredAt = given;
            MedicationAdministrationId = medicationAdministrationId;
            Stage = FirstDoseStage.Administered;
            ResolvedAt = now;
            return;
        }

        Stage = DeliveredAt is not null
            ? FirstDoseStage.AwaitingAdministration
            : DispensedAt is not null
                ? FirstDoseStage.AwaitingDelivery
                : FirstDoseStage.AwaitingDispense;
    }

    /// <summary>
    /// Closes it without a dose, for a reason that is a decision rather than a gap. Never counted as
    /// a breach: an order somebody discontinued is not a first dose anybody is waiting for.
    /// </summary>
    public void CloseWithoutAdministration(DateTimeOffset now, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Closing a first-dose record without a dose needs a reason.", nameof(reason));

        if (!IsOpen)
            return;

        LastEvaluatedAt = now;
        Stage = FirstDoseStage.ClosedWithoutAdministration;
        ClosureReason = reason.Trim();
        ResolvedAt = now;
    }

    /// <summary>
    /// Marks the SLA exceeded, once. Returns true only on the transition, which is what makes
    /// "escalate exactly once" a property of the row rather than of whoever happens to call it.
    /// </summary>
    public bool Breach(DateTimeOffset now)
    {
        LastEvaluatedAt = now;

        if (BreachedAt is not null || !IsOpen)
            return false;

        BreachedAt = now;
        return true;
    }

    /// <summary>
    /// Records that the breach was escalated, and raises the event that tells somebody. Also once:
    /// the guard is on the row, so a second sweep — or a second process — cannot raise it again.
    /// Returns false when there is nothing new to say.
    /// </summary>
    public bool Escalate(DateTimeOffset now, Guid? pharmacyLocationId)
    {
        if (EscalatedAt is not null || BreachedAt is null || !IsOpen)
            return false;

        EscalatedAt = now;

        AddDomainEvent(new FirstDoseOverdueDomainEvent(
            Id,
            PharmacyOrderId,
            PatientId,
            pharmacyLocationId,
            Priority.ToString(),
            Stage.ToString(),
            FirstDoseRules.IsPharmacySide(Stage),
            ElapsedMinutes(now)));

        return true;
    }
}

/// <summary>
/// The first-dose and missed-dose rules (spec §12; HIS-120), as pure functions so they can be
/// argued with in a test rather than inferred from a handler.
/// </summary>
public static class FirstDoseRules
{
    /// <summary>
    /// Minutes from verification to administration before a first dose is late, per priority. A
    /// hospital sets its own; these are the shape the queue board already uses (HIS-062), scaled to
    /// a whole journey rather than one board stage.
    /// </summary>
    public const int BuiltInStatMinutes = 30;

    public const int BuiltInUrgentMinutes = 120;

    public const int BuiltInRoutineMinutes = 480;

    /// <summary>
    /// Whether a first dose has taken longer than its SLA allows. Null minutes means this priority
    /// is never late, the same convention <c>StageSlaMinutes</c> uses — a figure a hospital has not
    /// set must not silently become zero.
    /// </summary>
    public static bool IsLate(DateTimeOffset verifiedAt, DateTimeOffset now, int? slaMinutes) =>
        slaMinutes is { } minutes && minutes > 0 && now >= verifiedAt.AddMinutes(minutes);

    /// <summary>
    /// Whether a scheduled eMAR slot has gone silent: its time has passed by more than the round
    /// window and nobody has recorded any outcome at all.
    ///
    /// <para>
    /// The deliberate part is the <b>silence</b>. HIS-094's worklist is made of doses the ward said
    /// something about — held, refused, missed. This is the opposite case and the one nothing else
    /// sees, because a <see cref="MedicationAdministrationStatus.Scheduled"/> row that is never
    /// touched raises no event.
    /// </para>
    /// </summary>
    public static bool IsSilentGap(
        MedicationAdministrationStatus status,
        DateTimeOffset scheduledAt,
        DateTimeOffset now,
        int windowMinutes) =>
        status is MedicationAdministrationStatus.Scheduled
        && DoseReconciliation.IsPastScheduleWindow(scheduledAt, now, windowMinutes);

    /// <summary>
    /// Whether a stage means the pharmacy is the one holding things up. Used to say who a breach is
    /// for: an undispensed order is pharmacy's, a delivered one waiting on the eMAR is the ward's.
    /// Saying "late" without saying "whose" produces a list both sides assume is the other's.
    /// </summary>
    public static bool IsPharmacySide(FirstDoseStage stage) =>
        stage is FirstDoseStage.AwaitingDispense or FirstDoseStage.AwaitingDelivery;
}
