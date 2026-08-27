using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.ValidateWorkflowDefinitionDraft;

/// <summary>Validates the latest draft without publishing (SWF-SIM-001). Returns the error list — empty means publishable.</summary>
public sealed record ValidateWorkflowDefinitionDraftQuery(Guid DefinitionId)
    : IQuery<Result<IReadOnlyList<string>>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:read";
}
