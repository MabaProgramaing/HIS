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
            new TimelineSummary("orderStatusChanged", $"Order status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}", Enums: new Dictionary<string, string?> { ["previous"] = domainEvent.PreviousStatus.ToString(), ["next"] = domainEvent.NewStatus.ToString() }),
            nameof(ClinicalOrder),
            domainEvent.OrderId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
