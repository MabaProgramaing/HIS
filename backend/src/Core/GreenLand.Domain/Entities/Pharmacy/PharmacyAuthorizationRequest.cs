using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What is being asked for (spec §3.3, §6; HIS-085).</summary>
public enum PharmacyAuthorizationKind
{
    /// <summary>A medicine that is not on the formulary at all, for one patient.</summary>
    NonFormulary = 1,

    /// <summary>A formulary medicine whose use is restricted -- specialty, indication, seniority.</summary>
    RestrictedMedication = 2,

    /// <summary>A change to the formulary itself: add, remove, or alter a restriction.</summary>
    FormularyChange = 3,

    /// <summary>
    /// A restriction set aside now because the patient cannot wait, with the review raised after the
    /// fact (spec §6 "policy for emergency override of restrictions with reason and audit").
    /// </summary>
    EmergencyOverride = 4,
}

/// <summary>
/// Where the request stands (spec §3.2). <see cref="PendingExternalApproval"/> is the state that
/// exists because the decision is not pharmacy's: the request has left for the shared workflow
/// platform and pharmacy is waiting, which is a different thing from "submitted and sitting here".
/// </summary>
public enum PharmacyAuthorizationStatus
{
    Draft = 1,
    Submitted = 2,
    PendingExternalApproval = 3,
    Approved = 4,
    Rejected = 5,

    /// <summary>Sent back for more information. It may be resubmitted, which makes it a new version.</summary>
    Returned = 6,

    Cancelled = 7,
}

/// <summary>
/// A pharmacy request that somebody outside pharmacy has to decide (spec §3.2, §3.3, §6; HIS-085):
/// a non-formulary medicine for one patient, authorization to use a restricted one, a change to the
/// formulary, or an emergency override that was already taken and now needs reviewing.
///
/// The request keeps the platform's instance, task and correlation ids so a pharmacist can follow
/// the deep link to the task, and so an outcome arriving later can be matched to the thing it
/// decided. It does <em>not</em> reach into the platform's tables: the workflow is started and read
/// through the platform's own application seam, and this row is pharmacy's side of the conversation.
///
/// <see cref="RequestVersion"/> is what makes a late outcome safe. A returned request that is
/// resubmitted is a new version; an approval that arrives for version 1 after the request moved to
/// version 2 decided a question nobody is asking any more, and is ignored rather than applied.
/// </summary>
public sealed class PharmacyAuthorizationRequest : AuditableEntity
{
    public PharmacyAuthorizationKind Kind { get; private set; }

    public PharmacyAuthorizationStatus Status { get; private set; }

    /// <summary>The order this unblocks, when the request is about one patient's supply.</summary>
    public Guid? PharmacyOrderId { get; private set; }

    public Guid? MedicationConceptId { get; private set; }

    public Guid? PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? PharmacyLocationId { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>
    /// Why, from the coded list. Structured because "how often is this medicine requested for a
    /// failed first-line" is a question a formulary committee asks every quarter, and a paragraph
    /// cannot answer it.
    /// </summary>
    public Guid? ClinicalRationaleItemId { get; private set; }

    /// <summary>The narrative beside the code: the detail of this patient, which no list can hold.</summary>
    public string? RationaleNote { get; private set; }

    /// <summary>For a formulary change: what the requester wants the entry to become.</summary>
    public FormularyStatus? RequestedFormularyStatus { get; private set; }

    /// <summary>The version this request is on. A resubmission after a return is the next version.</summary>
    public int RequestVersion { get; private set; }

    /// <summary>The platform instance deciding the current version, once one has started.</summary>
    public Guid? WorkflowInstanceId { get; private set; }

    public Guid? WorkflowTaskId { get; private set; }

    /// <summary>The correlation id the start carried, so the two sides' logs line up (spec §37).</summary>
    public string? CorrelationId { get; private set; }

    /// <summary>The version the running instance was started for; an outcome for any other is stale.</summary>
    public int? WorkflowRequestVersion { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public string? DecisionReason { get; private set; }

    /// <summary>
    /// An override taken before any approval (spec §6). The reason is mandatory and the request is
    /// still submitted for review afterwards: the point of the record is that somebody looks at it.
    /// </summary>
    public bool WasEmergencyOverride { get; private set; }

    public DateTimeOffset? OverriddenAt { get; private set; }

    public Guid? OverriddenByUserId { get; private set; }

    private PharmacyAuthorizationRequest()
    {
    }

    public static PharmacyAuthorizationRequest Create(
        PharmacyAuthorizationKind kind,
        Guid requestedByUserId,
        DateTimeOffset requestedAt,
        Guid? pharmacyOrderId = null,
        Guid? medicationConceptId = null,
        Guid? patientId = null,
        Guid? encounterId = null,
        Guid? pharmacyLocationId = null,
        Guid? clinicalRationaleItemId = null,
        string? rationaleNote = null,
        FormularyStatus? requestedFormularyStatus = null)
    {
        if (requestedByUserId == Guid.Empty)
            throw new ArgumentException("A requester is required.", nameof(requestedByUserId));

        // A request about one patient's supply has to say which medicine; a formulary change has to
        // say which entry. Either way, "what is this about" is not optional.
        if (medicationConceptId is null)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        if (kind is not PharmacyAuthorizationKind.FormularyChange && pharmacyOrderId is null)
            throw new ArgumentException("A patient-level request names the order it is about.", nameof(pharmacyOrderId));

        if (kind is PharmacyAuthorizationKind.FormularyChange && requestedFormularyStatus is null)
            throw new ArgumentException("A formulary change says what the entry should become.", nameof(requestedFormularyStatus));

        return new PharmacyAuthorizationRequest
        {
            Kind = kind,
            Status = PharmacyAuthorizationStatus.Draft,
            PharmacyOrderId = pharmacyOrderId,
            MedicationConceptId = medicationConceptId,
            PatientId = patientId,
            EncounterId = encounterId,
            PharmacyLocationId = pharmacyLocationId,
            RequestedByUserId = requestedByUserId,
            RequestedAt = requestedAt,
            ClinicalRationaleItemId = clinicalRationaleItemId,
            RationaleNote = Trimmed(rationaleNote),
            RequestedFormularyStatus = requestedFormularyStatus,
            RequestVersion = 1,
        };
    }

    /// <summary>Sends the request for a decision. Raises the event the workflow start seam listens for.</summary>
    public void Submit(DateTimeOffset at)
    {
        if (Status is not (PharmacyAuthorizationStatus.Draft or PharmacyAuthorizationStatus.Returned))
            throw new InvalidOperationException($"A request in status '{Status}' cannot be submitted.");

        // A resubmission after a return answers a different question from the one that was returned,
        // so it is a new version and the old instance's outcome no longer applies to it.
        if (Status is PharmacyAuthorizationStatus.Returned)
        {
            RequestVersion++;
            WorkflowInstanceId = null;
            WorkflowTaskId = null;
            WorkflowRequestVersion = null;
            CorrelationId = null;
        }

        Status = PharmacyAuthorizationStatus.Submitted;

        AddDomainEvent(new PharmacyAuthorizationRequestedDomainEvent(
            Id, Kind.ToString(), RequestVersion, PharmacyOrderId, MedicationConceptId, PatientId, PharmacyLocationId));
    }

    /// <summary>The shared platform took it: the decision is now somebody else's and pharmacy waits.</summary>
    public void MarkPendingExternalApproval(Guid workflowInstanceId, string? correlationId, DateTimeOffset at)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("A workflow instance is required.", nameof(workflowInstanceId));

        if (Status is not PharmacyAuthorizationStatus.Submitted)
            throw new InvalidOperationException($"A request in status '{Status}' has not been submitted.");

        Status = PharmacyAuthorizationStatus.PendingExternalApproval;
        WorkflowInstanceId = workflowInstanceId;
        WorkflowRequestVersion = RequestVersion;
        CorrelationId = Trimmed(correlationId);
    }

    /// <summary>The platform's task that a pharmacist can deep-link to.</summary>
    public void LinkTask(Guid workflowTaskId) => WorkflowTaskId = workflowTaskId;

    /// <summary>
    /// Whether an outcome quoting <paramref name="requestVersion"/> still decides this request. A
    /// stale outcome is not an error: it answered a question that has since been rewritten.
    /// </summary>
    public bool AcceptsOutcomeFor(int requestVersion) =>
        Status is PharmacyAuthorizationStatus.Submitted or PharmacyAuthorizationStatus.PendingExternalApproval
        && RequestVersion == requestVersion;

    public void Approve(DateTimeOffset at, Guid? decidedByUserId, string? reason = null)
    {
        Decide(PharmacyAuthorizationStatus.Approved, at, decidedByUserId, reason);

        AddDomainEvent(new PharmacyAuthorizationDecidedDomainEvent(
            Id, Kind.ToString(), approved: true, PharmacyOrderId, MedicationConceptId, RequestedFormularyStatus?.ToString()));
    }

    public void Reject(DateTimeOffset at, Guid? decidedByUserId, string? reason)
    {
        Decide(PharmacyAuthorizationStatus.Rejected, at, decidedByUserId, reason);

        AddDomainEvent(new PharmacyAuthorizationDecidedDomainEvent(
            Id, Kind.ToString(), approved: false, PharmacyOrderId, MedicationConceptId, null));
    }

    /// <summary>Sent back for more information; the requester may resubmit, as a new version.</summary>
    public void Return(DateTimeOffset at, Guid? decidedByUserId, string? reason)
    {
        Decide(PharmacyAuthorizationStatus.Returned, at, decidedByUserId, reason);

        WorkflowInstanceId = null;
        WorkflowTaskId = null;
        WorkflowRequestVersion = null;
    }

    /// <summary>
    /// Withdraws the request (HIS-209). Records who withdrew it and why, and raises
    /// <see cref="PharmacyAuthorizationCancelledDomainEvent"/>.
    ///
    /// <para>
    /// <b>It does NOT route through <see cref="Decide"/>, and must not start.</b> <c>Decide</c> enforces
    /// spec §47 — <i>"the person who raised a request cannot decide it"</i> — by throwing when the actor is
    /// the requester. A withdrawal is precisely the case where the requester acts on their own request, so
    /// routing it through <c>Decide</c> would throw on the main path. The three fields are set directly
    /// instead, the way <see cref="Return"/> nulls its own three afterwards.
    /// </para>
    ///
    /// <para>
    /// <b>An already-decided request is refused rather than silently ignored (HIS-209).</b> This used to
    /// open <c>if (IsDecided) return;</c>, so withdrawing an approved authorization did nothing and told
    /// nobody. Every sibling in this codebase throws instead — <c>Cheque.Cancel</c>, <c>ClinicalOrder.Cancel</c>
    /// — and for a controlled-substance authorization a withdrawal that silently does not happen is the
    /// worst of the three possible answers: the caller believes the request is gone and it is still live.
    /// </para>
    /// </summary>
    public void Cancel(DateTimeOffset at, Guid cancelledByUserId, string reason)
    {
        if (IsDecided)
            throw new InvalidOperationException($"A request in status '{Status}' can no longer be withdrawn.");

        if (cancelledByUserId == Guid.Empty)
            throw new ArgumentException("The person withdrawing a request is required.", nameof(cancelledByUserId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A withdrawal is recorded with its reason.", nameof(reason));

        Status = PharmacyAuthorizationStatus.Cancelled;
        DecidedAt = at;
        DecidedByUserId = cancelledByUserId;
        DecisionReason = reason.Trim();

        AddDomainEvent(new PharmacyAuthorizationCancelledDomainEvent(
            Id, Kind.ToString(), cancelledByUserId, PharmacyOrderId, MedicationConceptId));
    }

    /// <summary>
    /// Records that the restriction was set aside before any approval (spec §6). The request stays
    /// open and is still submitted afterwards: an override nobody reviews is not an override policy,
    /// it is an unlocked door.
    /// </summary>
    public void RecordEmergencyOverride(Guid overriddenByUserId, DateTimeOffset at, string reason)
    {
        if (overriddenByUserId == Guid.Empty)
            throw new ArgumentException("The person taking the override is required.", nameof(overriddenByUserId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("An emergency override is recorded with its reason.", nameof(reason));

        WasEmergencyOverride = true;
        OverriddenAt = at;
        OverriddenByUserId = overriddenByUserId;
        RationaleNote = reason.Trim();
    }

    public bool IsDecided => Status is PharmacyAuthorizationStatus.Approved
        or PharmacyAuthorizationStatus.Rejected
        or PharmacyAuthorizationStatus.Cancelled;

    /// <summary>
    /// Whether this request lets the order proceed now: approved, or an emergency override that has
    /// been taken and is awaiting its review.
    /// </summary>
    public bool Authorizes => Status is PharmacyAuthorizationStatus.Approved
        || (WasEmergencyOverride && Status is not (PharmacyAuthorizationStatus.Rejected or PharmacyAuthorizationStatus.Cancelled));

    private void Decide(PharmacyAuthorizationStatus status, DateTimeOffset at, Guid? decidedByUserId, string? reason)
    {
        if (IsDecided)
            throw new InvalidOperationException($"A request in status '{Status}' has already been decided.");

        // Requester is not approver (spec §47). The point of sending a non-formulary request outside
        // pharmacy is that somebody else says yes; approving your own request is the request
        // answering itself.
        if (decidedByUserId is { } decider && decider == RequestedByUserId)
            throw new ArgumentException("The person who raised a request cannot decide it.", nameof(decidedByUserId));

        Status = status;
        DecidedAt = at;
        DecidedByUserId = decidedByUserId;
        DecisionReason = Trimmed(reason);
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
