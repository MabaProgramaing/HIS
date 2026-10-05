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

        var statusEnums = new Dictionary<string, string?> { ["previous"] = domainEvent.PreviousStatus.ToString(), ["next"] = domainEvent.NewStatus.ToString() };
        var summary = domainEvent.NewStatus == ConsultationStatus.Completed && !string.IsNullOrWhiteSpace(domainEvent.Response)
            ? new TimelineSummary("consultationStatusChangedWithResponse", $"Consultation status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus} — {domainEvent.Response}", Text: new Dictionary<string, string?> { ["response"] = domainEvent.Response }, Enums: statusEnums)
            : new TimelineSummary("consultationStatusChanged", $"Consultation status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}", Enums: statusEnums);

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
