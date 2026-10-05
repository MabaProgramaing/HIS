using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.EventHandlers;

public sealed class DischargeSummaryFinalizedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<DischargeSummaryFinalizedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<DischargeSummaryFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.DischargeSummaryFinalized,
            dateTimeProvider.UtcNow,
            new TimelineSummary("dischargeSummaryFinalized", "Discharge summary finalized"),
            nameof(DischargeSummary),
            domainEvent.DischargeSummaryId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
