using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class EmployeeTransferredIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EmployeeTransferredDomainEvent>>
{
    public Task Handle(DomainEventNotification<EmployeeTransferredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "EMR/HIS", IntegrationEventTypes.EmployeeTransferred,
            new { e.EmployeeId, e.OldPositionId, e.NewPositionId, e.OldManagerId, e.NewManagerId }, e.OccurredOn, cancellationToken);
    }
}
