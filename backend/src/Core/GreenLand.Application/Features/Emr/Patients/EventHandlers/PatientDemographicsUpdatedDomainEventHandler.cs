using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.EventHandlers;

public sealed class PatientDemographicsUpdatedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PatientDemographicsUpdatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PatientDemographicsUpdatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PatientDemographicsUpdated,
            dateTimeProvider.UtcNow,
            new TimelineSummary("patientDemographicsUpdated", "Patient demographics updated"),
            nameof(Patient),
            domainEvent.PatientId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
