using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.EventHandlers;

public sealed class MedicationAdministrationRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<MedicationAdministrationRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<MedicationAdministrationRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.MedicationAdministrationRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("medicationAdministrationRecorded", $"{domainEvent.MedicationName}: {domainEvent.Status}", Text: new Dictionary<string, string?> { ["medication"] = domainEvent.MedicationName }, Enums: new Dictionary<string, string?> { ["status"] = domainEvent.Status.ToString() }),
            nameof(MedicationAdministration),
            domainEvent.AdministrationId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
