using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Notifications.Commands.MarkWorkflowNotificationRead;

public sealed record MarkWorkflowNotificationReadCommand(Guid NotificationId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:notifications:read";
}
