using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in a <see cref="CompensationChangeRequest"/>'s HR/Finance approval chain
/// -- an append-only audit trail, mirroring <see cref="PayrollRunApproval"/>.</summary>
public sealed class CompensationChangeRequestApproval : AuditableEntity
{
    public Guid CompensationChangeRequestId { get; private set; }

    public CompensationApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private CompensationChangeRequestApproval()
    {
    }

    public static CompensationChangeRequestApproval Create(
        Guid compensationChangeRequestId, CompensationApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (compensationChangeRequestId == Guid.Empty)
            throw new ArgumentException("Compensation change request is required.", nameof(compensationChangeRequestId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new CompensationChangeRequestApproval
        {
            CompensationChangeRequestId = compensationChangeRequestId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
