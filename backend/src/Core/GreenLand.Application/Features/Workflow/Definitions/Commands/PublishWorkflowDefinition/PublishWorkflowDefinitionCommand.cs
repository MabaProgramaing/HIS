using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.PublishWorkflowDefinition;

/// <summary>
/// Validates the definition's latest draft graph and publishes it (spec §10). Any previously
/// published version is deprecated so exactly one version is effective for new instances; in-flight
/// instances keep the version they started on. Returns the published version number.
/// </summary>
public sealed record PublishWorkflowDefinitionCommand(Guid DefinitionId)
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:publish";
}
