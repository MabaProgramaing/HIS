using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.CreateWorkflowDefinition;

public sealed record CreateWorkflowDefinitionCommand(
    string Code,
    string Name,
    string SourceModule,
    string EntityType,
    string? Description,
    string StepsJson)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:manage";
}
