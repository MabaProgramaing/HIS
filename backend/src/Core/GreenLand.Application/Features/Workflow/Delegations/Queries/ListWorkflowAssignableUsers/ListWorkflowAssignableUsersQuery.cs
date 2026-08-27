using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Delegations.Queries.ListWorkflowAssignableUsers;

/// <summary>
/// Minimal directory (id + username) of active users, for picking a delegate or reassignment
/// target. Deliberately exposes nothing else — full user administration stays behind admin:users:*.
/// </summary>
public sealed record ListWorkflowAssignableUsersQuery()
    : IQuery<Result<IReadOnlyList<WorkflowAssignableUserDto>>>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:read";
}

public sealed record WorkflowAssignableUserDto(Guid Id, string Username);
