using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowInstance;

public sealed record GetWorkflowInstanceQuery(Guid InstanceId)
    : IQuery<Result<WorkflowInstanceDetailDto>>, IRequirePermission
{
    public string PermissionCode => "workflow:instances:read";
}
