using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Assessments.EventHandlers;

public sealed class AssessmentRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<AssessmentRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AssessmentRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.AssessmentRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("assessmentRecorded", $"Assessment recorded: {domainEvent.AssessmentType}", Text: new Dictionary<string, string?> { ["assessmentType"] = domainEvent.AssessmentType }),
            nameof(Assessment),
            domainEvent.AssessmentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
