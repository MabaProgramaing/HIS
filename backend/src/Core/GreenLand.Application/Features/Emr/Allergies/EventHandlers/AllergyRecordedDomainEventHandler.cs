using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Allergies.EventHandlers;

public sealed class AllergyRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<AllergyRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AllergyRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.AllergyRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("allergyRecorded", $"Allergy recorded: {domainEvent.Allergen} ({domainEvent.Criticality} criticality)", Text: new Dictionary<string, string?> { ["allergen"] = domainEvent.Allergen }, Enums: new Dictionary<string, string?> { ["criticality"] = domainEvent.Criticality.ToString() }),
            nameof(Allergy),
            domainEvent.AllergyId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
