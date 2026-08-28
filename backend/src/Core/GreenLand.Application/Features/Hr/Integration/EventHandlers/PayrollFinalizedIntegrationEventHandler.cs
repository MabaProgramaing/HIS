using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class PayrollFinalizedIntegrationEventHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PayrollFinalizedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PayrollFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            HrIntegrationEnvelope.Build(IntegrationEventTypes.PayrollFinalized, "PayrollRun", e.PayrollRunId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["payPeriodStart"] = e.PayPeriodStart.ToString("O"),
                    ["payPeriodEnd"] = e.PayPeriodEnd.ToString("O"),
                    ["finalizedAt"] = e.FinalizedAt.ToString("O"),
                },
                correlation, currentUser, facilityId: e.FacilityId),
            cancellationToken);
    }
}
