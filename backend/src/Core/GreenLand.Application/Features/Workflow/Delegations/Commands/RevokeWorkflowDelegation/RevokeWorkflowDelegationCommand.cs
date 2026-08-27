using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Delegations.Commands.RevokeWorkflowDelegation;

public sealed record RevokeWorkflowDelegationCommand(Guid DelegationId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:delegations:manage";
}
