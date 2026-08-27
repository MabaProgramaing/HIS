using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.EventHandlers;

public sealed class AnatomicalFindingStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<AnatomicalFindingStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AnatomicalFindingStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.AnatomicalFindingStatusChanged,
            dateTimeProvider.UtcNow,
            $"Anatomical finding status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}",
            nameof(AnatomicalFinding),
            domainEvent.FindingId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
