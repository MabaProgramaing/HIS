using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Triage.EventHandlers;

public sealed class TriageRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<TriageRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<TriageRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.TriageRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("triageRecorded", $"Triage recorded (acuity {domainEvent.AcuityLevel})", Text: new Dictionary<string, string?> { ["acuity"] = domainEvent.AcuityLevel.ToString() }),
            nameof(TriageAssessment),
            domainEvent.TriageAssessmentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
