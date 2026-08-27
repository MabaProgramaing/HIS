using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Notifications.Commands.MarkWorkflowNotificationRead;

public sealed class MarkWorkflowNotificationReadCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkWorkflowNotificationReadCommand, Result>
{
    public async Task<Result> Handle(MarkWorkflowNotificationReadCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var notification = await dbContext.WorkflowNotifications
            .FirstOrDefaultAsync(n => n.Id == request.NotificationId, cancellationToken);
        if (notification is null)
            return Result.Failure(Error.NotFound(
                "WorkflowNotification.NotFound", $"Notification '{request.NotificationId}' was not found."));

        if (notification.RecipientId != currentUser.UserId)
            return Result.Failure(Error.Forbidden(
                "WorkflowNotification.NotRecipient", "This notification does not belong to you."));

        notification.MarkRead(dateTimeProvider.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
