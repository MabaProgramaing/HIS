namespace GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;

/// <summary>The HR expense-claim onboarding contract, mirroring <c>HrRequisitionWorkflowCodes</c>: stable codes both sides agree on.</summary>
public static class HrExpenseClaimWorkflowCodes
{
    public const string DefinitionCode = "hr-expense-claim-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "ExpenseClaim";

    /// <summary>Stage 2 -- reuses the same role Requisition's finance stage uses (see
    /// <c>HrRequisitionWorkflowCodes.FinanceReviewerRole</c>'s doc comment): one real-world Finance
    /// department role, not a bespoke one per HR entity it happens to review.</summary>
    public const string FinanceReviewerRole = "Finance Approver";
}
