using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Features.Emr.Vitals.EventHandlers;

public sealed class VitalSignsRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<VitalSignsRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<VitalSignsRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.VitalSignsRecorded,
            dateTimeProvider.UtcNow,
            "Vital signs recorded",
            nameof(VitalSignsEntity),
            domainEvent.VitalSignsId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
