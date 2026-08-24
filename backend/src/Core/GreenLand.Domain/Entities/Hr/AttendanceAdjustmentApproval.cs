using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in an <see cref="AttendanceAdjustmentRequest"/>'s 2-stage approval chain -- an append-only audit trail, mirroring <see cref="RequisitionApproval"/>.</summary>
public sealed class AttendanceAdjustmentApproval : AuditableEntity
{
    public Guid AttendanceAdjustmentRequestId { get; private set; }

    public AttendanceAdjustmentStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private AttendanceAdjustmentApproval()
    {
    }

    public static AttendanceAdjustmentApproval Create(
        Guid attendanceAdjustmentRequestId, AttendanceAdjustmentStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (attendanceAdjustmentRequestId == Guid.Empty)
            throw new ArgumentException("Attendance adjustment request is required.", nameof(attendanceAdjustmentRequestId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new AttendanceAdjustmentApproval
        {
            AttendanceAdjustmentRequestId = attendanceAdjustmentRequestId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
