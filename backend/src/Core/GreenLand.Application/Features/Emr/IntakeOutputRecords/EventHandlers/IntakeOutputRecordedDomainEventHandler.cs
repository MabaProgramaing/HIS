using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.EventHandlers;

public sealed class IntakeOutputRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<IntakeOutputRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<IntakeOutputRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.IntakeOutputRecorded,
            dateTimeProvider.UtcNow,
            $"{domainEvent.Type} recorded: {domainEvent.AmountMl} mL",
            nameof(IntakeOutputRecord),
            domainEvent.IntakeOutputRecordId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
