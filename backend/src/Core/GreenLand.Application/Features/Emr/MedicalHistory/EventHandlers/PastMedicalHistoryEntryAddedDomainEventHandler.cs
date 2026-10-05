using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicalHistory.EventHandlers;

public sealed class PastMedicalHistoryEntryAddedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PastMedicalHistoryEntryAddedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PastMedicalHistoryEntryAddedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PastMedicalHistoryAdded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("pastMedicalHistoryAdded", $"Past medical history added: {domainEvent.Condition}", Text: new Dictionary<string, string?> { ["condition"] = domainEvent.Condition }),
            nameof(PastMedicalHistoryEntry),
            domainEvent.EntryId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
