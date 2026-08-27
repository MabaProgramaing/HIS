using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowTimeline;

/// <summary>The human-readable process timeline (spec §52), projected from the append-only audit trail.</summary>
public sealed record GetWorkflowTimelineQuery(Guid InstanceId)
    : IQuery<Result<IReadOnlyList<WorkflowTimelineEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:instances:read";
}
