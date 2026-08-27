using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ImagingStudies.EventHandlers;

public sealed class ImagingStudyReportedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ImagingStudyReportedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ImagingStudyReportedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ImagingStudyReported,
            dateTimeProvider.UtcNow,
            $"Imaging report available: {domainEvent.BodyPart}",
            nameof(ImagingStudy),
            domainEvent.ImagingStudyId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
