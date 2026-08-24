namespace GreenLand.Domain.Entities.Hr;

/// <summary>The fixed HR-then-Finance review chain spec §60 describes -- the same 2-stage shape as
/// <see cref="PayrollApprovalStage"/>.</summary>
public enum CompensationApprovalStage
{
    HrReview,
    FinanceReview
}
