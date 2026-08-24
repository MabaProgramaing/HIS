using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded governance decision in a <see cref="PrivilegeRequest"/>'s approval chain.</summary>
public sealed class PrivilegeApproval : AuditableEntity
{
    public Guid PrivilegeRequestId { get; private set; }

    public PrivilegeApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private PrivilegeApproval()
    {
    }

    public static PrivilegeApproval Create(
        Guid privilegeRequestId, PrivilegeApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (privilegeRequestId == Guid.Empty)
            throw new ArgumentException("Privilege request is required.", nameof(privilegeRequestId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new PrivilegeApproval
        {
            PrivilegeRequestId = privilegeRequestId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
