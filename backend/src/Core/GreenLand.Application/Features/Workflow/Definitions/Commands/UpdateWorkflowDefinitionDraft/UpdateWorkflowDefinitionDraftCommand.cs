using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.UpdateWorkflowDefinitionDraft;

/// <summary>
/// Edits the definition's draft steps. If the latest version is published/deprecated a NEW draft
/// version is created instead of mutating it (SWF-VER-001). Returns the draft version id.
/// </summary>
public sealed record UpdateWorkflowDefinitionDraftCommand(
    Guid DefinitionId,
    string StepsJson,
    string? ChangeReason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:manage";
}
