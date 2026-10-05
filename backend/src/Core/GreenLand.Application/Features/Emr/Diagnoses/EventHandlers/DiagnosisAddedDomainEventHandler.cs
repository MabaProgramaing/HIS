using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Diagnoses.EventHandlers;

public sealed class DiagnosisAddedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<DiagnosisAddedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<DiagnosisAddedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.DiagnosisRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("diagnosisAdded", $"{domainEvent.DiagnosisType} diagnosis: {domainEvent.Display}", Text: new Dictionary<string, string?> { ["diagnosis"] = domainEvent.Display }, Enums: new Dictionary<string, string?> { ["diagnosisType"] = domainEvent.DiagnosisType.ToString() }),
            nameof(Diagnosis),
            domainEvent.DiagnosisId,
            domainEvent.EncounterId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
