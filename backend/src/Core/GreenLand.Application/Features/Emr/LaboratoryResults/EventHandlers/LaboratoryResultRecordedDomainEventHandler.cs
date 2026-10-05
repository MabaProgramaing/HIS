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
        var testNameText = new Dictionary<string, string?> { ["testName"] = domainEvent.TestName };
        var summary = domainEvent.CriticalFlag
            ? new TimelineSummary("criticalLaboratoryResultRecorded", $"Laboratory result recorded: {domainEvent.TestName} (CRITICAL)", Text: testNameText)
            : new TimelineSummary("laboratoryResultRecorded", $"Laboratory result recorded: {domainEvent.TestName}", Text: testNameText);

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.LaboratoryResultRecorded,
            dateTimeProvider.UtcNow,
            summary,
            nameof(LaboratoryResult),
            domainEvent.LaboratoryResultId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
