using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.MarkMyNotificationsRead;

public sealed class MarkMyNotificationsReadCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkMyNotificationsReadCommand, Result>
{
    public async Task<Result> Handle(MarkMyNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Notification.NoUser", "Sign in to read notifications."));

        // Only ever the caller's own: someone else's id simply is not found.
        var query = dbContext.BillingNotifications.Where(n => n.AppUserId == userId && n.ReadAt == null);

        if (request.Id is { } id)
            query = query.Where(n => n.Id == id);

        var unread = await query.ToListAsync(cancellationToken);

        if (request.Id is not null && unread.Count == 0 && !await dbContext.BillingNotifications.AnyAsync(n => n.Id == request.Id && n.AppUserId == userId, cancellationToken))
            return Result.Failure(Error.NotFound("Notification.NotFound", "The notification was not found."));

        var now = dateTimeProvider.UtcNow;

        foreach (var notification in unread)
            notification.MarkRead(now);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
