using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Notifications.Commands.MarkNotificationRead;

public sealed record MarkNotificationReadCommand(Guid NotificationId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class MarkNotificationReadCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkNotificationReadCommand, Result>
{
    public async Task<Result> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var repository = unitOfWork.Repository<Notification>();
        var notification = await repository.GetByIdAsync(request.NotificationId, cancellationToken);

        if (notification is null)
            return Result.Failure(Error.NotFound("Notification.NotFound", $"Notification '{request.NotificationId}' was not found."));

        if (notification.RecipientEmployeeId != employeeResult.Value.Id)
            return Result.Failure(Error.Forbidden("Notification.NotYours", "You can only mark your own notifications as read."));

        if (notification.Channel != NotificationChannel.InApp)
            return Result.Failure(Error.Conflict("Notification.NotInApp", "Only an in-app notification can be marked read."));

        if (!notification.IsRead)
        {
            notification.MarkRead(dateTimeProvider.UtcNow);
            repository.Update(notification);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
