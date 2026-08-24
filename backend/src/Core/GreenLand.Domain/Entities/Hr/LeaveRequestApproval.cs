using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in a <see cref="LeaveRequest"/>'s approval chain -- an append-only audit
/// trail, mirroring <see cref="AttendanceAdjustmentApproval"/>.</summary>
public sealed class LeaveRequestApproval : AuditableEntity
{
    public Guid LeaveRequestId { get; private set; }

    public LeaveRequestApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private LeaveRequestApproval()
    {
    }

    public static LeaveRequestApproval Create(
        Guid leaveRequestId, LeaveRequestApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (leaveRequestId == Guid.Empty)
            throw new ArgumentException("Leave request is required.", nameof(leaveRequestId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new LeaveRequestApproval
        {
            LeaveRequestId = leaveRequestId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
