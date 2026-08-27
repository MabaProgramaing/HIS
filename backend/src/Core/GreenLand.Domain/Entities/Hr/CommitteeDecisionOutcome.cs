namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Outcome of a <see cref="CommitteeDecision"/> (spec §208). A committee's real decision space is wider
/// than <see cref="ApprovalDecision"/>'s plain Approved/Rejected (used by a single approver on a
/// <see cref="PrivilegeApproval"/>) -- a committee can also defer for more information or approve with
/// conditions, so this is its own enum rather than reusing <see cref="ApprovalDecision"/> or
/// <see cref="PrivilegeRequestStatus"/>.
/// </summary>
public enum CommitteeDecisionOutcome
{
    Approved = 1,
    Rejected = 2,
    Deferred = 3,
    ConditionallyApproved = 4
}
