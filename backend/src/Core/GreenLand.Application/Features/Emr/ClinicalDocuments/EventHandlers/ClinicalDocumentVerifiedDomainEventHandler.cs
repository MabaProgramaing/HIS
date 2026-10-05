using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.EventHandlers;

public sealed class ClinicalDocumentVerifiedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalDocumentVerifiedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalDocumentVerifiedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.DocumentVerified,
            dateTimeProvider.UtcNow,
            new TimelineSummary("documentVerified", "Document verified"),
            nameof(ClinicalDocument),
            domainEvent.DocumentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
