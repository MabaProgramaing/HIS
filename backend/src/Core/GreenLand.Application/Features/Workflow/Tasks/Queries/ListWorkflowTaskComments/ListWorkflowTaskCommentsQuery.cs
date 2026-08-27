using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.ListWorkflowTaskComments;

public sealed record ListWorkflowTaskCommentsQuery(Guid TaskId)
    : IQuery<Result<IReadOnlyList<WorkflowTaskCommentDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:read";
}
