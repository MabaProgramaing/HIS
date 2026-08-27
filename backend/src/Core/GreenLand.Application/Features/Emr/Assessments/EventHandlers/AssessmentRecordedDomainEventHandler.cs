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
            $"Assessment recorded: {domainEvent.AssessmentType}",
            nameof(Assessment),
            domainEvent.AssessmentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
