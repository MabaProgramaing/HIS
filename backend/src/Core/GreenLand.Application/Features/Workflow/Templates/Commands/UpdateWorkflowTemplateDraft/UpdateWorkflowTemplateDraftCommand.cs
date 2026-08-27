using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.UpdateWorkflowTemplateDraft;

/// <summary>Edits the template's draft; a new draft version is created when the latest is published (NTF-TPL-005).</summary>
public sealed record UpdateWorkflowTemplateDraftCommand(
    Guid TemplateId,
    string Subject,
    string Body,
    string AllowedVariablesCsv)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:templates:manage";
}
