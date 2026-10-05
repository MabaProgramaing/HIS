using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Allergies.EventHandlers;

public sealed class AllergyStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<AllergyStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AllergyStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.AllergyStatusChanged,
            dateTimeProvider.UtcNow,
            new TimelineSummary("allergyStatusChanged", $"Allergy status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}", Enums: new Dictionary<string, string?> { ["previous"] = domainEvent.PreviousStatus.ToString(), ["next"] = domainEvent.NewStatus.ToString() }),
            nameof(Allergy),
            domainEvent.AllergyId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
