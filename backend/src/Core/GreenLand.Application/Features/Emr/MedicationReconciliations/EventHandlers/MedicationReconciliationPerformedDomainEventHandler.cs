using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.EventHandlers;

public sealed class MedicationReconciliationPerformedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<MedicationReconciliationPerformedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<MedicationReconciliationPerformedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.MedicationReconciliationPerformed,
            dateTimeProvider.UtcNow,
            $"Medication reconciliation ({domainEvent.TransitionType}): {domainEvent.Classification}",
            nameof(MedicationReconciliation),
            domainEvent.MedicationReconciliationId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
