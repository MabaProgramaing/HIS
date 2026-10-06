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

        var summary = string.IsNullOrWhiteSpace(domainEvent.OverrideReason)
            ? new TimelineSummary("clinicalAlertResponded", $"Clinical alert {domainEvent.Status}", Enums: new Dictionary<string, string?> { ["status"] = domainEvent.Status.ToString() })
            : new TimelineSummary("clinicalAlertRespondedWithReason", $"Clinical alert {domainEvent.Status} ({domainEvent.OverrideReason})", Text: new Dictionary<string, string?> { ["reason"] = domainEvent.OverrideReason }, Enums: new Dictionary<string, string?> { ["status"] = domainEvent.Status.ToString() });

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
