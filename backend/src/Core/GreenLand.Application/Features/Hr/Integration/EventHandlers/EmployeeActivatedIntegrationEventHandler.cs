using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeActivatedIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<EmployeeActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeActivatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.EmployeeActivated, "Employee", e.EmployeeId, e.OccurredOn,
                new Dictionary<string, string> { ["employeeId"] = e.EmployeeId.ToString() },
                correlation, currentUser),
            cancellationToken);
    }
}
