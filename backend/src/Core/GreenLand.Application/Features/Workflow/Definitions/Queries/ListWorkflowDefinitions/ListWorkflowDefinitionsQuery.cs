using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Definitions.DTOs;

namespace GreenLand.Application.Features.Workflow.Definitions.Queries.ListWorkflowDefinitions;

public sealed record ListWorkflowDefinitionsQuery(bool IncludeArchived)
    : IQuery<Result<IReadOnlyList<WorkflowDefinitionSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:definitions:read";
}
