using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeActivatedIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EmployeeActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeActivatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "Identity/EMR", IntegrationEventTypes.EmployeeActivated,
            new { e.EmployeeId }, e.OccurredOn, cancellationToken);
    }
}
