using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;

public sealed class ClinicalAlertRaisedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalAlertRaisedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalAlertRaisedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ClinicalAlertRaised,
            dateTimeProvider.UtcNow,
            $"Clinical alert raised ({domainEvent.Severity}): {domainEvent.Message}",
            nameof(ClinicalAlert),
            domainEvent.AlertId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
