using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.PathologyReports.EventHandlers;

public sealed class PathologyReportAmendedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PathologyReportAmendedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PathologyReportAmendedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PathologyReportAmended,
            dateTimeProvider.UtcNow,
            new TimelineSummary("pathologyReportAmended", "Pathology report amended"),
            nameof(PathologyReport),
            domainEvent.PathologyReportId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
