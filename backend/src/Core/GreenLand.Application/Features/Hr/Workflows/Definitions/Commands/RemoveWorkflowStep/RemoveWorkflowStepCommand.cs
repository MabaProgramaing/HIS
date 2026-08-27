using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.RemoveWorkflowStep;

public sealed record RemoveWorkflowStepCommand(Guid WorkflowDefinitionId, Guid StepId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
