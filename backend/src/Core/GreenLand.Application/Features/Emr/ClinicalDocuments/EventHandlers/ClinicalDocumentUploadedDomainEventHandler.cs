using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.EventHandlers;

public sealed class ClinicalDocumentUploadedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalDocumentUploadedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalDocumentUploadedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.DocumentUploaded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("documentUploaded", $"Document uploaded: {domainEvent.FileName} ({domainEvent.DocumentType})", Text: new Dictionary<string, string?> { ["fileName"] = domainEvent.FileName }, Enums: new Dictionary<string, string?> { ["documentType"] = domainEvent.DocumentType.ToString() }),
            nameof(ClinicalDocument),
            domainEvent.DocumentId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
