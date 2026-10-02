using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.RunBillingNotifications;

public sealed class RunBillingNotificationsCommandHandler(BillingNotificationDispatcher dispatcher)
    : IRequestHandler<RunBillingNotificationsCommand, Result<NotificationRunResult>>
{
    public async Task<Result<NotificationRunResult>> Handle(RunBillingNotificationsCommand request, CancellationToken cancellationToken) =>
        Result.Success(await dispatcher.RunAsync(cancellationToken));
}
