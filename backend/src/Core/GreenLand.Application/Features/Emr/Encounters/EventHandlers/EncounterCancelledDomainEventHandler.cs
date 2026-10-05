using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Encounters.EventHandlers;

public sealed class EncounterCancelledDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<EncounterCancelledDomainEvent>>
{
    public async Task Handle(DomainEventNotification<EncounterCancelledDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.EncounterCancelled,
            dateTimeProvider.UtcNow,
            new TimelineSummary("encounterCancelled", $"Encounter cancelled: {domainEvent.Reason}", Text: new Dictionary<string, string?> { ["reason"] = domainEvent.Reason }),
            nameof(Encounter),
            domainEvent.EncounterId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
