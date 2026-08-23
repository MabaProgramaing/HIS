using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.AppUsers.EventHandlers;

/// <summary>
/// Cache invalidation lives here, driven by the domain event — not as a scattered
/// cache.Remove() call inside the command handler that made the write.
/// </summary>
public sealed class AppUserCreatedDomainEventHandler(ICacheService cacheService, ILogger<AppUserCreatedDomainEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppUserCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AppUserCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        logger.LogInformation("Domain event: AppUser {AppUserId} was created at {OccurredOn}",
            notification.DomainEvent.AppUserId, notification.DomainEvent.OccurredOn);

        await cacheService.RemoveByPrefixAsync("appusers:", cancellationToken);
    }
}
