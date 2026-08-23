using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.EventHandlers;

public sealed class ClinicalOrderStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalOrderStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalOrderStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.OrderStatusChanged,
            dateTimeProvider.UtcNow,
            $"Order status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}",
            nameof(ClinicalOrder),
            domainEvent.OrderId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
