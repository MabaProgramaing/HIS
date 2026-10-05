using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.EventHandlers;

public sealed class PatientConfidentialityChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<PatientConfidentialityChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PatientConfidentialityChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.PatientConfidentialityChanged,
            dateTimeProvider.UtcNow,
            new TimelineSummary("patientConfidentialityChanged", $"Patient confidentiality classification changed to {domainEvent.NewLevel}", Enums: new Dictionary<string, string?> { ["level"] = domainEvent.NewLevel.ToString() }),
            nameof(Patient),
            domainEvent.PatientId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
