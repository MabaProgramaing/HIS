using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in an <see cref="ExpenseClaim"/>'s Manager/Finance approval chain -- an
/// append-only audit trail, mirroring <see cref="PayrollRunApproval"/>.</summary>
public sealed class ExpenseClaimApproval : AuditableEntity
{
    public Guid ExpenseClaimId { get; private set; }

    public ExpenseApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private ExpenseClaimApproval()
    {
    }

    public static ExpenseClaimApproval Create(
        Guid expenseClaimId, ExpenseApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (expenseClaimId == Guid.Empty)
            throw new ArgumentException("Expense claim is required.", nameof(expenseClaimId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new ExpenseClaimApproval
        {
            ExpenseClaimId = expenseClaimId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
