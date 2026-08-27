using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.AddWorkflowTaskComment;

public sealed record AddWorkflowTaskCommentCommand(Guid TaskId, string Text)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "workflow:tasks:read";
}
