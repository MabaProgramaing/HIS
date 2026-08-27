using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.ListMyWorkflowTasks;

/// <summary>The current user's slice of the unified inbox (My Tasks / My Approvals / Overdue / History).</summary>
public sealed record ListMyWorkflowTasksQuery(
    WorkflowTaskStatus? Status,
    WorkflowTaskType? TaskType,
    bool OverdueOnly,
    int PageNumber,
    int PageSize)
    : IQuery<Result<PagedResult<WorkflowTaskDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:read";
}
