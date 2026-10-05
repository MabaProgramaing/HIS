using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.EventHandlers;

public sealed class EncounterCompletedDomainEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EncounterCompletedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<EncounterCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == domainEvent.EncounterId)
            .Select(e => new { e.Facility, e.Department, e.ProviderId })
            .FirstOrDefaultAsync(cancellationToken);

        var summary = domainEvent.Disposition is null
            ? new TimelineSummary("encounterCompleted", "Encounter completed")
            : new TimelineSummary("encounterCompletedWithDisposition", $"Encounter completed — {domainEvent.Disposition}", Enums: new Dictionary<string, string?> { ["disposition"] = domainEvent.Disposition.Value.ToString() });

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.EncounterCompleted,
            domainEvent.EndedAt,
            summary,
            nameof(Encounter),
            domainEvent.EncounterId,
            domainEvent.EncounterId,
            encounter?.ProviderId,
            encounter?.Facility,
            encounter?.Department);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
