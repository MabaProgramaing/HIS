using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.EventHandlers;

public sealed class LaboratoryResultRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<LaboratoryResultRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<LaboratoryResultRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        var criticalSuffix = domainEvent.CriticalFlag ? " (CRITICAL)" : string.Empty;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.LaboratoryResultRecorded,
            dateTimeProvider.UtcNow,
            $"Laboratory result recorded: {domainEvent.TestName}{criticalSuffix}",
            nameof(LaboratoryResult),
            domainEvent.LaboratoryResultId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
