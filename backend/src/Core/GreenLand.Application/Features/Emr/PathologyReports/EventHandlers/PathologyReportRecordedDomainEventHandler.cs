using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.PathologyReports.EventHandlers;

public sealed class PathologyReportRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PathologyReportRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PathologyReportRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PathologyReportRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("pathologyReportRecorded", $"Pathology report recorded: {domainEvent.SpecimenDescription}", Text: new Dictionary<string, string?> { ["specimen"] = domainEvent.SpecimenDescription }),
            nameof(PathologyReport),
            domainEvent.PathologyReportId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
