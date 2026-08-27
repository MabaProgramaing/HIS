using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Delegations.DTOs;

namespace GreenLand.Application.Features.Workflow.Delegations.Queries.ListMyWorkflowDelegations;

/// <summary>Delegations the current user has given and received ("Delegated by Me" / "Delegated to Me", spec §28).</summary>
public sealed record ListMyWorkflowDelegationsQuery()
    : IQuery<Result<IReadOnlyList<WorkflowDelegationDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:delegations:manage";
}
