using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.ReassignWorkflowTask;

/// <summary>
/// Supervisory reassignment of an open task to another active user, with a mandatory reason.
/// The audit trail records from/to and the acting supervisor (spec §51 Task Assigned/Reassigned).
/// </summary>
public sealed record ReassignWorkflowTaskCommand(Guid TaskId, Guid NewAssigneeId, string Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:reassign";
}
