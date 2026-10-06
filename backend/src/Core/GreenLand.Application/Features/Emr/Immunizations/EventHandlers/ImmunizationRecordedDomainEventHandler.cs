using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Immunizations.EventHandlers;

public sealed class ImmunizationRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ImmunizationRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ImmunizationRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ImmunizationRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("immunizationRecorded", $"Immunization: {domainEvent.VaccineName}", Text: new Dictionary<string, string?> { ["vaccine"] = domainEvent.VaccineName }),
            nameof(Immunization),
            domainEvent.ImmunizationId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
