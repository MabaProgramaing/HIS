using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.ListWorkflowDefinitions;

public sealed record ListWorkflowDefinitionsQuery(string? EntityType, bool? IsActive) : IQuery<Result<List<WorkflowDefinitionSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
