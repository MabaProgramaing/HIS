using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.EventHandlers;

public sealed class PregnancyRecordCreatedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PregnancyRecordCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PregnancyRecordCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PregnancyRecordCreated,
            dateTimeProvider.UtcNow,
            new TimelineSummary("pregnancyRecordCreated", $"Pregnancy record created — EDD {domainEvent.EstimatedDueDate:yyyy-MM-dd}", Text: new Dictionary<string, string?> { ["dueDate"] = domainEvent.EstimatedDueDate.ToString("yyyy-MM-dd") }),
            nameof(PregnancyRecord),
            domainEvent.PregnancyRecordId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
