using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.CreateWorkflowDefinition;

/// <summary>Starts unpublished (<c>IsActive = false</c>) -- add steps with <c>AddWorkflowStepCommand</c>,
/// then publish with <c>ActivateWorkflowDefinitionCommand</c>.</summary>
public sealed record CreateWorkflowDefinitionCommand(string Key, string Name, string? Description, string EntityType)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
