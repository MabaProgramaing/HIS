using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReturnCompensationChangeRequestForModification;

/// <summary>Reachable only through <c>ApplyCompensationWorkflowOutcomeHandler</c> today -- the shared workflow
/// platform's task-decide UI is the only place a human can currently choose "Return" over "Reject" for a
/// compensation change request. No controller route exists (nothing in the old local-engine design exposed
/// this as a direct HR action either -- see <see cref="Domain.Entities.Hr.CompensationChangeRequest"/>).</summary>
public sealed record ReturnCompensationChangeRequestForModificationCommand(Guid Id, Guid ApproverId, string? Reason)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:compensation:write";
}
