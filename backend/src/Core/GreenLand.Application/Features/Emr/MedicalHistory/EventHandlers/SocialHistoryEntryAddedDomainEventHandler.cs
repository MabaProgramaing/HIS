using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicalHistory.EventHandlers;

public sealed class SocialHistoryEntryAddedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<SocialHistoryEntryAddedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<SocialHistoryEntryAddedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.SocialHistoryAdded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("socialHistoryAdded", $"Social history added: {domainEvent.Category}", Enums: new Dictionary<string, string?> { ["category"] = domainEvent.Category.ToString() }),
            nameof(SocialHistoryEntry),
            domainEvent.EntryId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
