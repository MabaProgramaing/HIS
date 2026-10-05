using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.EventHandlers;

public sealed class AnatomicalFindingRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<AnatomicalFindingRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AnatomicalFindingRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var encounterId = await dbContext.AnatomicalFindings.AsNoTracking()
            .Where(f => f.Id == domainEvent.FindingId)
            .Select(f => f.EncounterId)
            .FirstOrDefaultAsync(cancellationToken);

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.AnatomicalFindingRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("anatomicalFindingRecorded", $"Anatomical finding recorded: {domainEvent.FindingType}", Text: new Dictionary<string, string?> { ["findingType"] = domainEvent.FindingType }),
            nameof(AnatomicalFinding),
            domainEvent.FindingId,
            encounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
