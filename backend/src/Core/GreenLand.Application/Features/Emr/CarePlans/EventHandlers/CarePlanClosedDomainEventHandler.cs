using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.CarePlans.EventHandlers;

public sealed class CarePlanClosedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<CarePlanClosedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<CarePlanClosedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.CarePlanClosed,
            dateTimeProvider.UtcNow,
            new TimelineSummary("carePlanClosed", $"Care plan closed: {domainEvent.Status}", Enums: new Dictionary<string, string?> { ["status"] = domainEvent.Status.ToString() }),
            nameof(CarePlan),
            domainEvent.CarePlanId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
