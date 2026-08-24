namespace GreenLand.Domain.Entities.Hr;

/// <summary>A fixed 2-stage chain (Manager, then Finance) applied to every claim -- no configurable
/// per-category/amount approval-threshold catalog exists anywhere in this build to condition the Finance
/// stage on, so every claim goes through both stages, mirroring <see cref="PayrollApprovalStage"/>'s
/// always-both-stages shape rather than fabricating a threshold system the spec never defines.</summary>
public enum ExpenseApprovalStage
{
    ManagerReview,
    FinanceReview
}
