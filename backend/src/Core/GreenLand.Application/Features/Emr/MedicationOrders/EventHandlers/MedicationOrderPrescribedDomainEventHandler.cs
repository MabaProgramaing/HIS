using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationOrders.EventHandlers;

public sealed class MedicationOrderPrescribedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.MedicationPrescribed,
            dateTimeProvider.UtcNow,
            new TimelineSummary("medicationPrescribed", $"Medication prescribed: {domainEvent.MedicationName}", Text: new Dictionary<string, string?> { ["medication"] = domainEvent.MedicationName }),
            nameof(MedicationOrder),
            domainEvent.MedicationOrderId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
