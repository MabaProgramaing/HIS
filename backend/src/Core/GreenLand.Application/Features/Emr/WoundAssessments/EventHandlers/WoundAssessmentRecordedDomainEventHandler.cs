using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.WoundAssessments.EventHandlers;

public sealed class WoundAssessmentRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<WoundAssessmentRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WoundAssessmentRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.WoundAssessmentRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("woundAssessmentRecorded", $"Wound assessment recorded: {domainEvent.Location}", Text: new Dictionary<string, string?> { ["location"] = domainEvent.Location }),
            nameof(WoundAssessment),
            domainEvent.WoundAssessmentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
