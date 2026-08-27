using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class CredentialExpiredIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<CredentialExpiredDomainEvent>>
{
    public Task Handle(DomainEventNotification<CredentialExpiredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "EMR/HIS", IntegrationEventTypes.CredentialExpired,
            new { e.CredentialId, e.EmployeeId, e.ExpiryDate }, e.OccurredOn, cancellationToken);
    }
}
