using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.ReassignWorkflowStep;

/// <summary>Admin override -- unlike <c>DecideWorkflowStepCommand</c>/<c>DelegateWorkflowApprovalsCommand</c>,
/// <see cref="NewApproverEmployeeId"/> is deliberately a client-supplied id, not resolved via
/// <c>ICurrentEmployeeResolver</c>: this is an admin acting on someone else's step, not a self-service action.</summary>
public sealed record ReassignWorkflowStepCommand(Guid WorkflowStepInstanceId, Guid NewApproverEmployeeId, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
