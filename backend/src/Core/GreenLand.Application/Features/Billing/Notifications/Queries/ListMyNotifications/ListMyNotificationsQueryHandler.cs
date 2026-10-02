using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Notifications.Queries.ListMyNotifications;

public sealed class ListMyNotificationsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListMyNotificationsQuery, Result<MyNotificationsDto>>
{
    public async Task<Result<MyNotificationsDto>> Handle(ListMyNotificationsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Success(new MyNotificationsDto(0, []));

        var mine = dbContext.BillingNotifications.AsNoTracking().Where(n => n.AppUserId == userId);

        if (!request.IncludeOtherChannels)
            mine = mine.Where(n => n.Channel == BillingNotificationChannel.InApp);

        var unread = await mine.CountAsync(n => n.ReadAt == null && n.Channel == BillingNotificationChannel.InApp, cancellationToken);

        if (request.UnreadOnly)
            mine = mine.Where(n => n.ReadAt == null);

        // Newest first by Id (a time-ordered GUID): the SQLite test fixture cannot ORDER BY a DateTimeOffset column.
        var items = await mine.OrderByDescending(n => n.Id).Take(Math.Clamp(request.Limit, 1, 200)).ToListAsync(cancellationToken);

        return Result.Success(new MyNotificationsDto(
            unread,
            items.Select(n => new MyNotificationDto(
                n.Id, n.Channel.ToString(), n.AlertType, n.Severity, n.Title, n.Body, n.OccurredAt, n.IsRead, n.Status.ToString(), n.StatusDetail))
            .ToList()));
    }
}
