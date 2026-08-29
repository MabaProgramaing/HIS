using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeTransferredIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<EmployeeTransferredDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeTransferredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        var payload = new Dictionary<string, string>
        {
            ["oldPositionId"] = e.OldPositionId.ToString(),
            ["newPositionId"] = e.NewPositionId.ToString(),
        };
        if (e.OldManagerId is { } oldManagerId)
            payload["oldManagerId"] = oldManagerId.ToString();
        if (e.NewManagerId is { } newManagerId)
            payload["newManagerId"] = newManagerId.ToString();

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.EmployeeTransferred, "Employee", e.EmployeeId, e.OccurredOn,
                payload, correlation, currentUser),
            cancellationToken);
    }
}
