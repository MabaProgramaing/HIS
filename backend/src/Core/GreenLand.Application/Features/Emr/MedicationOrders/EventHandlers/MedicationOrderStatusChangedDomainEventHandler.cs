using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationOrders.EventHandlers;

public sealed class MedicationOrderStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<MedicationOrderStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<MedicationOrderStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.MedicationStatusChanged,
            dateTimeProvider.UtcNow,
            new TimelineSummary("medicationStatusChanged", $"Medication status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}", Enums: new Dictionary<string, string?> { ["previous"] = domainEvent.PreviousStatus.ToString(), ["next"] = domainEvent.NewStatus.ToString() }),
            nameof(MedicationOrder),
            domainEvent.MedicationOrderId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
