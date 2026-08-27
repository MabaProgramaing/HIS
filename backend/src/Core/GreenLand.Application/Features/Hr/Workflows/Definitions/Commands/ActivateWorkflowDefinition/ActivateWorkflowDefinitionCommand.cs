using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.ActivateWorkflowDefinition;

public sealed record ActivateWorkflowDefinitionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
