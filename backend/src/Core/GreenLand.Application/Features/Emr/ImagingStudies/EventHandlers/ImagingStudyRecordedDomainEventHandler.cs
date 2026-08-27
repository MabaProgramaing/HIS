using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ImagingStudies.EventHandlers;

public sealed class ImagingStudyRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ImagingStudyRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ImagingStudyRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ImagingStudyRecorded,
            dateTimeProvider.UtcNow,
            $"Imaging study ordered: {domainEvent.Modality} - {domainEvent.BodyPart}",
            nameof(ImagingStudy),
            domainEvent.ImagingStudyId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
