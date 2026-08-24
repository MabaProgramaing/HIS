using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in a <see cref="RecruitmentRequisition"/>'s approval chain -- an append-only audit trail of who decided what, at which stage.</summary>
public sealed class RequisitionApproval : AuditableEntity
{
    public Guid RequisitionId { get; private set; }

    public RequisitionApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private RequisitionApproval()
    {
    }

    public static RequisitionApproval Create(
        Guid requisitionId, RequisitionApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (requisitionId == Guid.Empty)
            throw new ArgumentException("Requisition is required.", nameof(requisitionId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new RequisitionApproval
        {
            RequisitionId = requisitionId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
