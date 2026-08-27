using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.ClaimWorkflowTask;

/// <summary>Marks an assigned task as claimed/in-progress by its assignee (spec §15).</summary>
public sealed record ClaimWorkflowTaskCommand(Guid TaskId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:act";
}
