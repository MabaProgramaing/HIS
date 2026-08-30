using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeCreatedIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<EmployeeCreatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.EmployeeCreated, "Employee", e.EmployeeId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["employeeNumber"] = e.EmployeeNumber,
                    ["positionId"] = e.PositionId.ToString(),
                    ["hireDate"] = e.HireDate.ToString("O"),
                },
                correlation, currentUser),
            cancellationToken);
    }
}
