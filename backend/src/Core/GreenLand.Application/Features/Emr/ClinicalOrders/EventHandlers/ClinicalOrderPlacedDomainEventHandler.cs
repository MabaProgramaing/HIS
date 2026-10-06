using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.EventHandlers;

public sealed class ClinicalOrderPlacedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalOrderPlacedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalOrderPlacedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.OrderPlaced,
            dateTimeProvider.UtcNow,
            new TimelineSummary("orderPlaced", $"Order placed: {domainEvent.OrderType}", Enums: new Dictionary<string, string?> { ["orderType"] = domainEvent.OrderType.ToString() }),
            nameof(ClinicalOrder),
            domainEvent.OrderId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
