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
            $"Allergy status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}",
            nameof(Allergy),
            domainEvent.AllergyId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
