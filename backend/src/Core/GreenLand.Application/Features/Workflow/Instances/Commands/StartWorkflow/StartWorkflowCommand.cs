using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;

/// <summary>
/// Starts one instance of the currently published version of a definition. Idempotent per
/// business key (spec §11): a duplicate start for the same active business key returns the
/// existing instance id instead of creating a second instance.
/// </summary>
public sealed record StartWorkflowCommand(
    string DefinitionCode,
    string SourceEntityId,
    string BusinessKey,
    Dictionary<string, string>? Context)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:instances:start";
}
