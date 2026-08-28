namespace GreenLand.Application.Features.Workflow.Integration.HrCompensation;

/// <summary>The HR compensation-change onboarding contract, mirroring <c>HrLeaveWorkflowCodes</c>: stable
/// codes both sides agree on.</summary>
public static class HrCompensationWorkflowCodes
{
    public const string DefinitionCode = "hr-compensation-change-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "CompensationChangeRequest";
}
