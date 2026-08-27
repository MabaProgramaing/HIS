using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.ListWorkflowInstances;

public sealed record ListWorkflowInstancesQuery(
    string? DefinitionCode,
    WorkflowInstanceStatus? Status,
    int PageNumber,
    int PageSize)
    : IQuery<Result<PagedResult<WorkflowInstanceSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:instances:read";
}
