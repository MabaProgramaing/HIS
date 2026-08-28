using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum RecordCorrectionStatus
{
    Requested = 1,
    Approved = 2,
    Rejected = 3,
    Withdrawn = 4,
}

/// <summary>
/// A request to correct something already signed into the record (spec §87).
///
/// Signed clinical records are never quietly edited, so when a clinician spots an error in one they
/// need a way to say so that is itself part of the record. This is that route: what is wrong, what
/// it should say, who asked, who decided, and why. Approving a request does not rewrite anything --
/// it authorises the correction, which is then made through the owning aggregate's own amendment or
/// entered-in-error path, and the decision stays here as the justification for it.
/// </summary>
public sealed class RecordCorrectionRequest : AuditableEntity
{
    public Guid PatientId { get; private set; }

    /// <summary>The kind of record being corrected, e.g. "ClinicalNote" or "LaboratoryResult".</summary>
    public string TargetEntityType { get; private set; } = null!;

    public Guid TargetEntityId { get; private set; }

    /// <summary>What the reader sees, captured at request time so the request stays readable after the correction.</summary>
    public string TargetDescription { get; private set; } = null!;

    public string WhatIsWrong { get; private set; } = null!;

    public string ProposedCorrection { get; private set; } = null!;

    /// <summary>Coded reason ("reason-amendment" catalog, policy §16); <see cref="Reason"/> keeps the text snapshot.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Reason { get; private set; }

    public RecordCorrectionStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewDecisionNotes { get; private set; }

    private RecordCorrectionRequest()
    {
    }

    public static RecordCorrectionRequest Create(
        Guid patientId,
        string targetEntityType,
        Guid targetEntityId,
        string targetDescription,
        string whatIsWrong,
        string proposedCorrection,
        Guid requestedBy,
        DateTimeOffset requestedAt,
        Guid? reasonItemId = null,
        string? reason = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(targetEntityType))
            throw new ArgumentException("The kind of record being corrected is required.", nameof(targetEntityType));

        if (targetEntityId == Guid.Empty)
            throw new ArgumentException("The record being corrected is required.", nameof(targetEntityId));

        if (string.IsNullOrWhiteSpace(whatIsWrong))
            throw new ArgumentException("What is wrong must be stated.", nameof(whatIsWrong));

        if (string.IsNullOrWhiteSpace(proposedCorrection))
            throw new ArgumentException("The proposed correction must be stated.", nameof(proposedCorrection));

        if (requestedBy == Guid.Empty)
            throw new ArgumentException("Requester is required.", nameof(requestedBy));

        return new RecordCorrectionRequest
        {
            PatientId = patientId,
            TargetEntityType = targetEntityType.Trim(),
            TargetEntityId = targetEntityId,
            TargetDescription = string.IsNullOrWhiteSpace(targetDescription) ? targetEntityType.Trim() : targetDescription.Trim(),
            WhatIsWrong = whatIsWrong.Trim(),
            ProposedCorrection = proposedCorrection.Trim(),
            ReasonItemId = reasonItemId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Status = RecordCorrectionStatus.Requested,
            RequestedBy = requestedBy,
            RequestedAt = requestedAt,
        };
    }

    public void Approve(Guid reviewerId, DateTimeOffset reviewedAt, string? notes) =>
        Decide(RecordCorrectionStatus.Approved, reviewerId, reviewedAt, notes, requireNotes: false);

    /// <summary>A rejection without a reason is not a decision the requester can act on.</summary>
    public void Reject(Guid reviewerId, DateTimeOffset reviewedAt, string notes) =>
        Decide(RecordCorrectionStatus.Rejected, reviewerId, reviewedAt, notes, requireNotes: true);

    public void Withdraw(Guid requesterId)
    {
        EnsureOpen();

        if (requesterId != RequestedBy)
            throw new InvalidOperationException("Only the clinician who raised the request can withdraw it.");

        Status = RecordCorrectionStatus.Withdrawn;
    }

    private void Decide(RecordCorrectionStatus status, Guid reviewerId, DateTimeOffset reviewedAt, string? notes, bool requireNotes)
    {
        EnsureOpen();

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        if (reviewerId == RequestedBy)
            throw new InvalidOperationException("A correction request cannot be reviewed by the clinician who raised it.");

        if (requireNotes && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("A rejection must say why.", nameof(notes));

        Status = status;
        ReviewedBy = reviewerId;
        ReviewedAt = reviewedAt;
        ReviewDecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    private void EnsureOpen()
    {
        if (Status != RecordCorrectionStatus.Requested)
            throw new InvalidOperationException($"This request has already been {Status.ToString().ToLowerInvariant()}.");
    }
}
