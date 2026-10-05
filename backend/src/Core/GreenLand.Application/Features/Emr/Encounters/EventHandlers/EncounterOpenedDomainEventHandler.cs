using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.EventHandlers;

/// <summary>
/// Populates the materialized ClinicalTimelineEvent projection — the timeline is never built
/// by joining clinical tables at read time (see PHASE_1_BLUEPRINT.md §2).
/// </summary>
public sealed class EncounterOpenedDomainEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EncounterOpenedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<EncounterOpenedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == domainEvent.EncounterId)
            .Select(e => new { e.Facility, e.Department, e.ProviderId })
            .FirstOrDefaultAsync(cancellationToken);

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.EncounterOpened,
            domainEvent.StartedAt,
            new TimelineSummary("encounterOpened", $"{domainEvent.EncounterType} encounter opened: {domainEvent.Reason}", Text: new Dictionary<string, string?> { ["reason"] = domainEvent.Reason }, Enums: new Dictionary<string, string?> { ["encounterType"] = domainEvent.EncounterType.ToString() }),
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
