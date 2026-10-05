using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.EventHandlers;

public sealed class EncounterTransferredDomainEventHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<EncounterTransferredDomainEvent>>
{
    public async Task Handle(DomainEventNotification<EncounterTransferredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var encounter = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == domainEvent.EncounterId)
            .Select(e => new { e.Facility, e.ProviderId })
            .FirstOrDefaultAsync(cancellationToken);

        var from = domainEvent.FromDepartment ?? domainEvent.FromLocation ?? "unspecified";
        var to = domainEvent.ToDepartment ?? domainEvent.ToLocation ?? "unspecified";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.EncounterTransferred,
            domainEvent.TransferredAt,
            new TimelineSummary("transferred", $"Transferred: {from} → {to}", Text: new Dictionary<string, string?> { ["from"] = from, ["to"] = to }),
            nameof(Encounter),
            domainEvent.EncounterId,
            domainEvent.EncounterId,
            encounter?.ProviderId,
            encounter?.Facility,
            domainEvent.ToDepartment);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
