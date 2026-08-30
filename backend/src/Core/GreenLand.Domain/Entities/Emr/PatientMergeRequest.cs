using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum PatientMergeStatus
{
    Requested = 1,
    Approved = 2,
    Rejected = 3,
    Executed = 4,
    Withdrawn = 5,
}

/// <summary>
/// A governed physical merge of two patient charts (spec §3).
///
/// Detection only ever says "these look like the same person"; making them one chart moves every
/// clinical record and cannot be casually undone, so it runs as request → second-person review →
/// explicit execution. No step deletes anything: the duplicate chart survives, deactivated, pointing
/// at the chart that absorbed it. Nobody reviews their own request, a rejection says why, and
/// execution is only reachable from an approval.
/// </summary>
public sealed class PatientMergeRequest : AuditableEntity
{
    /// <summary>The duplicate chart that will be absorbed and deactivated.</summary>
    public Guid SourcePatientId { get; private set; }

    /// <summary>The chart that survives and receives everything.</summary>
    public Guid TargetPatientId { get; private set; }

    public string Reason { get; private set; } = null!;

    public PatientMergeStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewNotes { get; private set; }

    public Guid? ExecutedBy { get; private set; }

    public DateTimeOffset? ExecutedAt { get; private set; }

    /// <summary>How many rows moved, per record type -- the receipt for what the merge actually did.</summary>
    public string? ExecutionSummary { get; private set; }

    private PatientMergeRequest()
    {
    }

    public static PatientMergeRequest Create(
        Guid sourcePatientId, Guid targetPatientId, string reason, Guid requestedBy, DateTimeOffset requestedAt)
    {
        if (sourcePatientId == Guid.Empty || targetPatientId == Guid.Empty)
            throw new ArgumentException("Both patients are required.", nameof(sourcePatientId));

        if (sourcePatientId == targetPatientId)
            throw new ArgumentException("A patient cannot be merged into itself.", nameof(targetPatientId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A merge needs a stated reason.", nameof(reason));

        if (requestedBy == Guid.Empty)
            throw new ArgumentException("The requesting user is required.", nameof(requestedBy));

        return new PatientMergeRequest
        {
            SourcePatientId = sourcePatientId,
            TargetPatientId = targetPatientId,
            Reason = reason.Trim(),
            Status = PatientMergeStatus.Requested,
            RequestedBy = requestedBy,
            RequestedAt = requestedAt,
        };
    }

    public void Approve(Guid reviewerId, DateTimeOffset reviewedAt, string? notes)
    {
        EnsureStatus(PatientMergeStatus.Requested, "Only an open request can be approved.");
        EnsureSecondPerson(reviewerId);

        Status = PatientMergeStatus.Approved;
        ReviewedBy = reviewerId;
        ReviewedAt = reviewedAt;
        ReviewNotes = Normalize(notes);
    }

    public void Reject(Guid reviewerId, DateTimeOffset reviewedAt, string notes)
    {
        EnsureStatus(PatientMergeStatus.Requested, "Only an open request can be rejected.");
        EnsureSecondPerson(reviewerId);

        if (string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("A rejection must say why.", nameof(notes));

        Status = PatientMergeStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAt = reviewedAt;
        ReviewNotes = notes.Trim();
    }

    public void Withdraw(Guid requesterId)
    {
        EnsureStatus(PatientMergeStatus.Requested, "Only an open request can be withdrawn.");

        if (requesterId != RequestedBy)
            throw new InvalidOperationException("Only the requester can withdraw a merge request.");

        Status = PatientMergeStatus.Withdrawn;
    }

    public void MarkExecuted(Guid executedBy, DateTimeOffset executedAt, string executionSummary)
    {
        EnsureStatus(PatientMergeStatus.Approved, "A merge executes only from an approval.");

        Status = PatientMergeStatus.Executed;
        ExecutedBy = executedBy;
        ExecutedAt = executedAt;
        ExecutionSummary = executionSummary;
    }

    private void EnsureStatus(PatientMergeStatus expected, string message)
    {
        if (Status != expected)
            throw new InvalidOperationException(message);
    }

    private void EnsureSecondPerson(Guid reviewerId)
    {
        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        if (reviewerId == RequestedBy)
            throw new InvalidOperationException("A merge cannot be reviewed by the person who requested it.");
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
