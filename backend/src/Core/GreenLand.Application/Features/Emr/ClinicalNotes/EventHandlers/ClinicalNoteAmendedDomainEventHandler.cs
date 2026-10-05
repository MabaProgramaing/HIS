using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.EventHandlers;

public sealed class ClinicalNoteAmendedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ClinicalNoteAmendedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalNoteAmendedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var summary = domainEvent.AmendmentType == ClinicalNoteAmendmentType.Correction
            ? new TimelineSummary("clinicalNoteCorrected", "Clinical note corrected")
            : new TimelineSummary("clinicalNoteAmended", "Clinical note amended");

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ClinicalNoteAmended,
            dateTimeProvider.UtcNow,
            summary,
            nameof(ClinicalNote),
            domainEvent.ClinicalNoteId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
