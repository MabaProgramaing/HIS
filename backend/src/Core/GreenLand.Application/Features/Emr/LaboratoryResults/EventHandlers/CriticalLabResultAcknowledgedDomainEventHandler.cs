using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.EventHandlers;

public sealed class CriticalLabResultAcknowledgedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<CriticalLabResultAcknowledgedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<CriticalLabResultAcknowledgedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.CriticalLabResultAcknowledged,
            dateTimeProvider.UtcNow,
            new TimelineSummary("criticalResultAcknowledged", $"Critical result acknowledged: {domainEvent.TestName}", Text: new Dictionary<string, string?> { ["testName"] = domainEvent.TestName }),
            nameof(LaboratoryResult),
            domainEvent.LaboratoryResultId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
