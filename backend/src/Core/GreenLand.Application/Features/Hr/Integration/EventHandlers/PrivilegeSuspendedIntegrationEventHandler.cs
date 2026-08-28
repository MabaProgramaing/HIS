using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class PrivilegeSuspendedIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PrivilegeSuspendedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PrivilegeSuspendedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.PrivilegeSuspended, "PrivilegeHistory", e.PrivilegeHistoryId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["employeeId"] = e.EmployeeId.ToString(),
                    ["clinicalPrivilegeId"] = e.ClinicalPrivilegeId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}
