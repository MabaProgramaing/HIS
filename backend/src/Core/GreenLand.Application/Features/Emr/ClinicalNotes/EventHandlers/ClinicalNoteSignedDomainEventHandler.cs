using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalNotes.EventHandlers;

public sealed class ClinicalNoteSignedDomainEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<ClinicalNoteSignedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ClinicalNoteSignedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ClinicalNoteSigned,
            domainEvent.SignedAt,
            new TimelineSummary("clinicalNoteSigned", $"{domainEvent.NoteType} signed", Enums: new Dictionary<string, string?> { ["noteType"] = domainEvent.NoteType.ToString() }),
            nameof(ClinicalNote),
            domainEvent.ClinicalNoteId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
