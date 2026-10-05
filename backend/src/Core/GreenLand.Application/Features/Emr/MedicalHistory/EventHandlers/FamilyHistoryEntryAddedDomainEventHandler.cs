using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicalHistory.EventHandlers;

public sealed class FamilyHistoryEntryAddedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<FamilyHistoryEntryAddedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<FamilyHistoryEntryAddedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.FamilyHistoryAdded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("familyHistoryAdded", $"Family history added: {domainEvent.Condition}", Text: new Dictionary<string, string?> { ["condition"] = domainEvent.Condition }),
            nameof(FamilyHistoryEntry),
            domainEvent.EntryId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
