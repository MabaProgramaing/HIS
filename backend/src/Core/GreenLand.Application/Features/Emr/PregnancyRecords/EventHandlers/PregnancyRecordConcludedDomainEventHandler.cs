using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.EventHandlers;

public sealed class PregnancyRecordConcludedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PregnancyRecordConcludedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PregnancyRecordConcludedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var summary = $"Pregnancy record concluded: {domainEvent.Status}";

        if (!string.IsNullOrWhiteSpace(domainEvent.Outcome))
            summary += $" — {domainEvent.Outcome}";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PregnancyRecordConcluded,
            dateTimeProvider.UtcNow,
            summary,
            nameof(PregnancyRecord),
            domainEvent.PregnancyRecordId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
