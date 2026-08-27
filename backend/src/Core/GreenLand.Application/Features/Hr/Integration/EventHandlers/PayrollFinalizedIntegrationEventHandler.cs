using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

public sealed class PayrollFinalizedIntegrationEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<PayrollFinalizedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PayrollFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return IntegrationMessageLogWriter.WriteAsync(
            dbContext, "Finance", IntegrationEventTypes.PayrollFinalized,
            new { e.PayrollRunId, e.FacilityId, e.PayPeriodStart, e.PayPeriodEnd, e.FinalizedAt }, e.OccurredOn, cancellationToken);
    }
}
