using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.GetMyWorkflowTask;

/// <summary>One task from the current user's inbox. Visibility is assignee-only here; broader views go through the instance detail (SWF-TASK-007).</summary>
public sealed record GetMyWorkflowTaskQuery(Guid TaskId)
    : IQuery<Result<WorkflowTaskDto>>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:read";
}
