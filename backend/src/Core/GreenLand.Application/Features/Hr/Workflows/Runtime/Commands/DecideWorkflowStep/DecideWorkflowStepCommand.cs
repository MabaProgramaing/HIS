using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DecideWorkflowStep;

/// <summary>Generic decide endpoint usable for ANY workflow-driven entity. This coarse permission only
/// gates "is this an authenticated employee who might have something to decide"; real per-step eligibility
/// (role/specific-user/manager-hierarchy/department-head resolution, active delegation, or step override)
/// is enforced inside <see cref="IWorkflowRuntime.DecideAsync"/> itself.</summary>
public sealed record DecideWorkflowStepCommand(Guid WorkflowInstanceId, WorkflowStepDecisionType Decision, string? Comments)
    : ICommand<Result<WorkflowDecisionOutcome>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:access";
}
