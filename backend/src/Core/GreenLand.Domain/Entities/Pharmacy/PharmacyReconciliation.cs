using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What the pharmacist decided about one medicine at a care transition (spec §29; HIS-095).
///
/// Wider than the EMR's own classification on purpose. The clinical record answers "what happens to
/// this order"; pharmacy also has to record that it could not answer yet
/// (<see cref="NeedsClarification"/>), and that a medicine is continuing under a different product
/// (<see cref="Substitute"/>). Both are decisions, and a review that cannot hold them pretends the
/// reconciliation is finished when it is not.
/// </summary>
public enum ReconciliationAction
{
    /// <summary>The medicine carries on unchanged.</summary>
    Continue = 1,

    /// <summary>It stops here.</summary>
    Stop = 2,

    /// <summary>Paused, to be revisited — not stopped.</summary>
    Hold = 3,

    /// <summary>Same medicine, different dose, route or frequency.</summary>
    Change = 4,

    /// <summary>Same intent, different product — a formulary equivalent, a brand the hospital stocks.</summary>
    Substitute = 5,

    /// <summary>Started at this transition; it was not on the list before.</summary>
    New = 6,

    /// <summary>
    /// The pharmacist cannot decide without the prescriber. This is the honest state that makes the
    /// review worth doing: a discrepancy nobody can resolve is the thing reconciliation exists to find.
    /// </summary>
    NeedsClarification = 7,
}

/// <summary>
/// Where the medication history came from (spec §29). Recorded because a list read off the patient's
/// own bottles and a list the patient recited from memory are not the same evidence, and the second
/// one is where reconciliation errors live.
/// </summary>
public enum MedicationHistorySource
{
    PatientOrFamily = 1,
    PreviousHospitalRecord = 2,
    CommunityPharmacyRecord = 3,
    PatientsOwnMedicines = 4,
    ReferralLetter = 5,

    /// <summary>No history could be obtained. Said out loud rather than left blank.</summary>
    NotObtained = 6,
}

/// <summary>How much the pharmacist trusts the history they took (spec §29).</summary>
public enum MedicationHistoryConfidence
{
    High = 1,
    Moderate = 2,
    Low = 3,
}

public enum PharmacyReconciliationStatus
{
    InProgress = 1,
    Completed = 2,
}

/// <summary>
/// Pharmacy's review of one care transition (spec §29; HIS-095).
///
/// The EMR owns the reconciliation itself — one row per order, classified by the prescriber. This is
/// the pharmacist's pass over it: where the history came from, how good it is, and a decision per
/// medicine, with the ones nobody could decide carried as discrepancies rather than dropped.
///
/// One review per (patient, encounter, transition). A second admission reconciliation for the same
/// encounter is the same review continuing, not a second opinion.
/// </summary>
public sealed class PharmacyReconciliationReview : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public MedicationTransitionType TransitionType { get; private set; }

    public PharmacyReconciliationStatus Status { get; private set; }

    /// <summary>Where the list came from. Null until a pharmacist says.</summary>
    public MedicationHistorySource? HistorySource { get; private set; }

    public MedicationHistoryConfidence? HistoryConfidence { get; private set; }

    public DateTimeOffset? HistoryObtainedAt { get; private set; }

    public Guid? HistoryTakenByUserId { get; private set; }

    public Guid? CompletedByUserId { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<PharmacyReconciliationItem> _items = [];

    public IReadOnlyCollection<PharmacyReconciliationItem> Items => _items.AsReadOnly();

    private PharmacyReconciliationReview()
    {
    }

    public static PharmacyReconciliationReview Start(
        Guid patientId, Guid encounterId, MedicationTransitionType transitionType)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("An encounter is required.", nameof(encounterId));

        return new PharmacyReconciliationReview
        {
            PatientId = patientId,
            EncounterId = encounterId,
            TransitionType = transitionType,
            Status = PharmacyReconciliationStatus.InProgress,
        };
    }

    /// <summary>
    /// Records where the history came from. <see cref="MedicationHistorySource.NotObtained"/> forces
    /// low confidence: a list nobody could obtain cannot be a list anybody trusts.
    /// </summary>
    public void RecordHistory(
        MedicationHistorySource source,
        MedicationHistoryConfidence confidence,
        DateTimeOffset obtainedAt,
        Guid takenByUserId,
        string? notes = null)
    {
        EnsureOpen();

        if (takenByUserId == Guid.Empty)
            throw new ArgumentException("The pharmacist taking the history is required.", nameof(takenByUserId));

        HistorySource = source;
        HistoryConfidence = source is MedicationHistorySource.NotObtained
            ? MedicationHistoryConfidence.Low
            : confidence;
        HistoryObtainedAt = obtainedAt;
        HistoryTakenByUserId = takenByUserId;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
    }

    public PharmacyReconciliationItem AddItem(
        string medicationDisplay,
        ReconciliationAction action,
        Guid? medicationOrderId = null,
        Guid? pharmacyOrderId = null,
        Guid? medicationReconciliationId = null)
    {
        EnsureOpen();

        var item = PharmacyReconciliationItem.Create(
            Id, medicationDisplay, action, medicationOrderId, pharmacyOrderId, medicationReconciliationId);

        _items.Add(item);
        return item;
    }

    /// <summary>
    /// Closes the review. Refused while any item still waits on the prescriber: a reconciliation
    /// signed off with an open discrepancy is the failure §29 is written against — it reads as
    /// "somebody checked" to everyone downstream.
    /// </summary>
    public void Complete(Guid completedByUserId, DateTimeOffset completedAt)
    {
        EnsureOpen();

        if (completedByUserId == Guid.Empty)
            throw new ArgumentException("A completing pharmacist is required.", nameof(completedByUserId));

        if (HistorySource is null)
            throw new InvalidOperationException("The medication history has to be recorded before the review is completed.");

        if (_items.Count == 0)
            throw new InvalidOperationException("A review with no medicines is not a reconciliation.");

        if (_items.Any(i => i.IsOpenDiscrepancy))
        {
            throw new InvalidOperationException(
                "The review still has a medicine waiting on the prescriber. Resolve it or record another decision first.");
        }

        Status = PharmacyReconciliationStatus.Completed;
        CompletedByUserId = completedByUserId;
        CompletedAt = completedAt;
    }

    private void EnsureOpen()
    {
        if (Status is not PharmacyReconciliationStatus.InProgress)
            throw new InvalidOperationException("The review is completed; a change to it is a new review.");
    }
}

/// <summary>
/// One medicine in a reconciliation review (spec §29; HIS-095), with the decision taken about it and
/// the question raised where there was one.
/// </summary>
public sealed class PharmacyReconciliationItem : AuditableEntity
{
    public Guid PharmacyReconciliationReviewId { get; private set; }

    /// <summary>The clinical order, where the medicine is one the hospital wrote.</summary>
    public Guid? MedicationOrderId { get; private set; }

    /// <summary>The pharmacy queue entry, where the order reached pharmacy.</summary>
    public Guid? PharmacyOrderId { get; private set; }

    /// <summary>The EMR reconciliation row this mirrors, where the decision came from there.</summary>
    public Guid? MedicationReconciliationId { get; private set; }

    public string MedicationDisplay { get; private set; } = null!;

    public ReconciliationAction Action { get; private set; }

    /// <summary>Why, from the coded list — so "what do we change at admission, and why" is answerable.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>The question put to the prescriber about this medicine (spec §16).</summary>
    public Guid? PrescriberClarificationId { get; private set; }

    /// <summary>The clinical intervention this decision was recorded as, where it was one (spec §18).</summary>
    public Guid? InterventionId { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>A medicine still waiting on the prescriber. What stops the review being signed off.</summary>
    public bool IsOpenDiscrepancy => Action is ReconciliationAction.NeedsClarification;

    private PharmacyReconciliationItem()
    {
    }

    internal static PharmacyReconciliationItem Create(
        Guid reviewId,
        string medicationDisplay,
        ReconciliationAction action,
        Guid? medicationOrderId,
        Guid? pharmacyOrderId,
        Guid? medicationReconciliationId)
    {
        if (string.IsNullOrWhiteSpace(medicationDisplay))
            throw new ArgumentException("A medicine is required.", nameof(medicationDisplay));

        return new PharmacyReconciliationItem
        {
            PharmacyReconciliationReviewId = reviewId,
            MedicationDisplay = medicationDisplay.Trim(),
            Action = action,
            MedicationOrderId = medicationOrderId,
            PharmacyOrderId = pharmacyOrderId,
            MedicationReconciliationId = medicationReconciliationId,
        };
    }

    public void Decide(
        ReconciliationAction action,
        Guid decidedByUserId,
        DateTimeOffset decidedAt,
        Guid? reasonItemId = null,
        string? notes = null)
    {
        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A deciding pharmacist is required.", nameof(decidedByUserId));

        if (ReconciliationRules.NeedsAReason(action) && reasonItemId is null)
        {
            throw new ArgumentException(
                "A medicine that stops, changes or is substituted has a reason — that is what makes the review readable later.",
                nameof(reasonItemId));
        }

        Action = action;
        ReasonItemId = reasonItemId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
    }

    /// <summary>Links the question raised with the prescriber about this medicine.</summary>
    public void AttachClarification(Guid clarificationId) => PrescriberClarificationId = clarificationId;

    /// <summary>Links the intervention this decision was recorded as.</summary>
    public void AttachIntervention(Guid interventionId) => InterventionId = interventionId;
}

/// <summary>The reconciliation rules (spec §29; HIS-095), as pure functions.</summary>
public static class ReconciliationRules
{
    /// <summary>
    /// Whether a decision has to name its reason. Continuing a medicine needs no explanation;
    /// stopping, changing or substituting one does, because those are the decisions somebody reads
    /// back at the next transition and asks "why".
    /// </summary>
    public static bool NeedsAReason(ReconciliationAction action) => action is
        ReconciliationAction.Stop
        or ReconciliationAction.Change
        or ReconciliationAction.Substitute
        or ReconciliationAction.Hold;

    /// <summary>Whether the decision is one only the prescriber can take.</summary>
    public static bool NeedsThePrescriber(ReconciliationAction action) =>
        action is ReconciliationAction.NeedsClarification;

    /// <summary>
    /// What pharmacy starts from when the EMR has already classified an order. A starting point, not
    /// a verdict: the pharmacist decides, and <see cref="MedicationReconciliationClassification.Unknown"/>
    /// becomes a question rather than a silent Continue.
    /// </summary>
    public static ReconciliationAction FromClassification(MedicationReconciliationClassification classification) =>
        classification switch
        {
            MedicationReconciliationClassification.Continue => ReconciliationAction.Continue,
            MedicationReconciliationClassification.Stop => ReconciliationAction.Stop,
            MedicationReconciliationClassification.Modify => ReconciliationAction.Change,
            MedicationReconciliationClassification.Hold => ReconciliationAction.Hold,
            MedicationReconciliationClassification.Replace => ReconciliationAction.Substitute,
            _ => ReconciliationAction.NeedsClarification,
        };
}
