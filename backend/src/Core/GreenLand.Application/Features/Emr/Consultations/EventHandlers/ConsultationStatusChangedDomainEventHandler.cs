using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Consultations.EventHandlers;

public sealed class ConsultationStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ConsultationStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ConsultationStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var summary = $"Consultation status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}";

        if (domainEvent.NewStatus == ConsultationStatus.Completed && !string.IsNullOrWhiteSpace(domainEvent.Response))
            summary += $" — {domainEvent.Response}";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ConsultationStatusChanged,
            dateTimeProvider.UtcNow,
            summary,
            nameof(Consultation),
            domainEvent.ConsultationId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
