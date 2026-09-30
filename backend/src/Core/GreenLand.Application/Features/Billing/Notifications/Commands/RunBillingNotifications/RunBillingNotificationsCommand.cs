using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.RunBillingNotifications;

/// <summary>Runs the notification engine now instead of waiting for the daily run. Safe to repeat: nobody is told twice in a day.</summary>
public sealed record RunBillingNotificationsCommand : ICommand<Result<NotificationRunResult>>, IRequirePermission
{
    public string PermissionCode => "billing:notifications:manage";
}
