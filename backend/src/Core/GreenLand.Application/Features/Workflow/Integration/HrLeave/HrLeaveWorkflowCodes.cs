namespace GreenLand.Application.Features.Workflow.Integration.HrLeave;

/// <summary>The HR leave onboarding contract (spec Appendix A/J.1): stable codes both sides agree on.</summary>
public static class HrLeaveWorkflowCodes
{
    public const string DefinitionCode = "hr-leave-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "LeaveRequest";
}
