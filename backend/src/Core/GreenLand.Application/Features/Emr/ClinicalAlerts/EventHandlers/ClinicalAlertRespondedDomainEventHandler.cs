using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;

public sealed class ClinicalAlertRespondedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalAlertRespondedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalAlertRespondedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var summary = $"Clinical alert {domainEvent.Status}";

        if (!string.IsNullOrWhiteSpace(domainEvent.OverrideReason))
            summary += $" ({domainEvent.OverrideReason})";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ClinicalAlertResponded,
            dateTimeProvider.UtcNow,
            summary,
            nameof(ClinicalAlert),
            domainEvent.AlertId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
