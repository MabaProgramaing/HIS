using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.CarePlans.EventHandlers;

public sealed class CarePlanCreatedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<CarePlanCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<CarePlanCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.CarePlanCreated,
            dateTimeProvider.UtcNow,
            new TimelineSummary("carePlanCreated", $"Care plan created: {domainEvent.ProblemDescription}", Text: new Dictionary<string, string?> { ["problem"] = domainEvent.ProblemDescription }),
            nameof(CarePlan),
            domainEvent.CarePlanId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
