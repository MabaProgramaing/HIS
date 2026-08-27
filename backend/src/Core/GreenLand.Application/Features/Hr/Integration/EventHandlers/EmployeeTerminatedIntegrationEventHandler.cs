using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeTerminatedIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EmployeeTerminatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeTerminatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "Identity/EMR", IntegrationEventTypes.EmployeeTerminated,
            new { e.EmployeeId, PreviousStatus = e.PreviousStatus.ToString() }, e.OccurredOn, cancellationToken);
    }
}
