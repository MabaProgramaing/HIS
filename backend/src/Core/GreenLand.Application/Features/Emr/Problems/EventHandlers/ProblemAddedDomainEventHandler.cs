using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Problems.EventHandlers;

public sealed class ProblemAddedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ProblemAddedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ProblemAddedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ProblemIdentified,
            dateTimeProvider.UtcNow,
            new TimelineSummary("problemIdentified", $"Problem identified: {domainEvent.Description}", Text: new Dictionary<string, string?> { ["problem"] = domainEvent.Description }),
            nameof(Problem),
            domainEvent.ProblemId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
