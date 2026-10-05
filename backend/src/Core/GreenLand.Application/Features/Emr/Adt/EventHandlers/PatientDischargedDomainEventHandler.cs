using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Adt.EventHandlers;

public sealed class PatientDischargedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PatientDischargedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PatientDischargedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PatientDischarged,
            dateTimeProvider.UtcNow,
            new TimelineSummary("patientDischarged", $"Patient discharged ({domainEvent.Disposition})", Enums: new Dictionary<string, string?> { ["disposition"] = domainEvent.Disposition.ToString() }),
            nameof(Admission),
            domainEvent.AdmissionId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
