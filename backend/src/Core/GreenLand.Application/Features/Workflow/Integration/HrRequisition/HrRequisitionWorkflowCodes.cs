namespace GreenLand.Application.Features.Workflow.Integration.HrRequisition;

/// <summary>The HR requisition onboarding contract, mirroring <c>HrLeaveWorkflowCodes</c>: stable codes both
/// sides agree on.</summary>
public static class HrRequisitionWorkflowCodes
{
    public const string DefinitionCode = "hr-requisition-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "RecruitmentRequisition";

    /// <summary>Stage 2 (spec §11 "HR"). Not seeded as an AppUser role membership by default -- an
    /// administrator must assign it before the platform can resolve this stage's assignee. Also reused,
    /// unchanged, as <c>HrAttendanceAdjustmentWorkflowCodes.HrReviewerRole</c>'s HR stage -- one real-world
    /// HR Officer role, not a bespoke one per HR entity it reviews.</summary>
    public const string HrReviewerRole = "HR Officer";

    /// <summary>Stage 3 (spec §11 "Finance"). Also reused, unchanged, as <c>HrExpenseClaimWorkflowCodes.FinanceReviewerRole</c>'s
    /// finance stage -- one real-world Finance department role, not a bespoke one per HR entity it reviews.</summary>
    public const string FinanceReviewerRole = "Finance Approver";

    /// <summary>Stage 4 (spec §11 "Executive") -- the final headcount authorization before the position can
    /// be published for candidates.</summary>
    public const string ExecutiveReviewerRole = "Executive Approver";
}
