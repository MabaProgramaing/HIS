using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;

/// <summary>
/// Records an approval decision (Approve/Reject) on a task assigned to the current user and
/// advances the workflow. A comment is mandatory for rejection (spec §16).
/// </summary>
public sealed record DecideWorkflowTaskCommand(
    Guid TaskId,
    WorkflowDecision Decision,
    string? Comment)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:act";
}
