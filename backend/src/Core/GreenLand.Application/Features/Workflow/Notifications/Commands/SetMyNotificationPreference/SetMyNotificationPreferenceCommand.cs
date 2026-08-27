using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Workflow.Notifications.Commands.SetMyNotificationPreference;

public sealed record SetMyNotificationPreferenceCommand(string Category, bool EmailEnabled)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "workflow:notifications:read";
}
