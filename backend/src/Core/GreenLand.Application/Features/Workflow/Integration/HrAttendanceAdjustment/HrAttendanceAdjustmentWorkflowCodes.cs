namespace GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;

/// <summary>The HR attendance-adjustment onboarding contract, mirroring <c>HrRequisitionWorkflowCodes</c>: stable codes both sides agree on.</summary>
public static class HrAttendanceAdjustmentWorkflowCodes
{
    public const string DefinitionCode = "hr-attendance-adjustment-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "AttendanceAdjustmentRequest";

    /// <summary>Stage 2 -- reuses the same role Requisition's HR stage uses (see
    /// <c>HrRequisitionWorkflowCodes.HrReviewerRole</c>'s doc comment): one real-world HR Officer role, not
    /// a bespoke one per HR entity it happens to review.</summary>
    public const string HrReviewerRole = "HR Officer";
}
