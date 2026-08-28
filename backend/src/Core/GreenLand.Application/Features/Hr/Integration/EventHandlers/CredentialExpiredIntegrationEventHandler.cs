using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class CredentialExpiredIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<CredentialExpiredDomainEvent>>
{
    public Task Handle(DomainEventNotification<CredentialExpiredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        var payload = new Dictionary<string, string> { ["employeeId"] = e.EmployeeId.ToString() };
        if (e.ExpiryDate is { } expiryDate)
            payload["expiryDate"] = expiryDate.ToString("O");

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.CredentialExpired, "Credential", e.CredentialId, e.OccurredOn,
                payload, correlation, currentUser),
            cancellationToken);
    }
}
