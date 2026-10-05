using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Consultations.EventHandlers;

public sealed class ConsultationRequestedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ConsultationRequestedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ConsultationRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ConsultationRequested,
            dateTimeProvider.UtcNow,
            new TimelineSummary("consultationRequested", $"Consultation requested: {domainEvent.RequestedSpecialty} — {domainEvent.ClinicalQuestion}", Text: new Dictionary<string, string?> { ["specialty"] = domainEvent.RequestedSpecialty, ["question"] = domainEvent.ClinicalQuestion }),
            nameof(Consultation),
            domainEvent.ConsultationId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
