using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Procedures.EventHandlers;

public sealed class ProcedureRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ProcedureRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ProcedureRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ProcedureRecorded,
            dateTimeProvider.UtcNow,
            new TimelineSummary("procedureRecorded", $"Procedure recorded: {domainEvent.ProcedureName}", Text: new Dictionary<string, string?> { ["procedure"] = domainEvent.ProcedureName }),
            nameof(ProcedureRecord),
            domainEvent.ProcedureRecordId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
