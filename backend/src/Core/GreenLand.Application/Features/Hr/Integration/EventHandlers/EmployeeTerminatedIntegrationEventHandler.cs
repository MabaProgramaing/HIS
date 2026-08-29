using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeTerminatedIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<EmployeeTerminatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeTerminatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.EmployeeTerminated, "Employee", e.EmployeeId, e.OccurredOn,
                new Dictionary<string, string> { ["previousStatus"] = e.PreviousStatus.ToString() },
                correlation, currentUser),
            cancellationToken);
    }
}
