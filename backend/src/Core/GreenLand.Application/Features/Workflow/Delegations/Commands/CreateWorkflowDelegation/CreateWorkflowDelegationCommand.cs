using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Delegations.Commands.CreateWorkflowDelegation;

/// <summary>The current user delegates their new workflow tasks to another user for a time window (spec §20).</summary>
public sealed record CreateWorkflowDelegationCommand(
    Guid DelegateId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? SourceModule,
    string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:delegations:manage";
}
