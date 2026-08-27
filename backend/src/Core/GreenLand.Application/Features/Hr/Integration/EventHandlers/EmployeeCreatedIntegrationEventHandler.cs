using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeCreatedIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EmployeeCreatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "Identity/EMR", IntegrationEventTypes.EmployeeCreated,
            new { e.EmployeeId, e.EmployeeNumber, e.PositionId, e.HireDate }, e.OccurredOn, cancellationToken);
    }
}
