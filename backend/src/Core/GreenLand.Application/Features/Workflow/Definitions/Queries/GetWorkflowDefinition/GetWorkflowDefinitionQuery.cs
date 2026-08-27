using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Definitions.DTOs;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.GetWorkflowDefinition;

public sealed record GetWorkflowDefinitionQuery(Guid DefinitionId)
    : IQuery<Result<WorkflowDefinitionDetailDto>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:read";
}
