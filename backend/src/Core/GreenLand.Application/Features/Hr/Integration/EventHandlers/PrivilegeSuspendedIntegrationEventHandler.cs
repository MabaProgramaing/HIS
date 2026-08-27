using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class PrivilegeSuspendedIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<PrivilegeSuspendedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PrivilegeSuspendedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "EMR/HIS", IntegrationEventTypes.PrivilegeSuspended,
            new { e.PrivilegeHistoryId, e.EmployeeId, e.ClinicalPrivilegeId }, e.OccurredOn, cancellationToken);
    }
}
