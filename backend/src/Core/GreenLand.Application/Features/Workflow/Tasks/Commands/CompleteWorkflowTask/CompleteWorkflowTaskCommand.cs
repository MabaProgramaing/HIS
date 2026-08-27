using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.CompleteWorkflowTask;

/// <summary>Completes a non-approval human task assigned to the current user and advances the workflow.</summary>
public sealed record CompleteWorkflowTaskCommand(Guid TaskId, string? Comment)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:act";
}
