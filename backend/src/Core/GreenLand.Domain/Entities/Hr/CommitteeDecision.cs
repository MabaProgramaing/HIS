using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A structured governance decision recorded at a <see cref="CommitteeMeeting"/> (spec §208) -- deliberately
/// a real record (summary, outcome, who recorded it, when) rather than only uploaded minutes.
/// <see cref="CaseReferenceType"/>/<see cref="CaseReferenceId"/> is the same generic-link convention
/// already used by <see cref="EmployeeDocument"/>/<see cref="Credential"/>'s RelatedEntityType/Id, letting
/// a decision point at a real case (e.g. a <see cref="PrivilegeRequest"/>) without a hard FK to every
/// possible case type. See <see cref="PrivilegeApproval.CommitteeDecisionId"/> for how Privileging links back.
/// </summary>
public sealed class CommitteeDecision : AuditableEntity
{
    public Guid CommitteeMeetingId { get; private set; }

    public string CaseReferenceType { get; private set; } = null!;

    public Guid CaseReferenceId { get; private set; }

    public string DecisionSummary { get; private set; } = null!;

    public CommitteeDecisionOutcome DecisionOutcome { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    public Guid RecordedByEmployeeId { get; private set; }

    private CommitteeDecision()
    {
    }

    public static CommitteeDecision Create(
        Guid committeeMeetingId,
        string caseReferenceType,
        Guid caseReferenceId,
        string decisionSummary,
        CommitteeDecisionOutcome decisionOutcome,
        DateTimeOffset decidedAt,
        Guid recordedByEmployeeId)
    {
        if (committeeMeetingId == Guid.Empty)
            throw new ArgumentException("Committee meeting is required.", nameof(committeeMeetingId));

        if (string.IsNullOrWhiteSpace(caseReferenceType))
            throw new ArgumentException("Case reference type is required.", nameof(caseReferenceType));

        if (caseReferenceId == Guid.Empty)
            throw new ArgumentException("Case reference id is required.", nameof(caseReferenceId));

        if (string.IsNullOrWhiteSpace(decisionSummary))
            throw new ArgumentException("Decision summary is required.", nameof(decisionSummary));

        if (recordedByEmployeeId == Guid.Empty)
            throw new ArgumentException("Recorded-by employee is required.", nameof(recordedByEmployeeId));

        return new CommitteeDecision
        {
            CommitteeMeetingId = committeeMeetingId,
            CaseReferenceType = caseReferenceType.Trim(),
            CaseReferenceId = caseReferenceId,
            DecisionSummary = decisionSummary.Trim(),
            DecisionOutcome = decisionOutcome,
            DecidedAt = decidedAt,
            RecordedByEmployeeId = recordedByEmployeeId
        };
    }
}
