using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Problems.EventHandlers;

public sealed class ProblemStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ProblemStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ProblemStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ProblemStatusChanged,
            dateTimeProvider.UtcNow,
            $"Problem status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}",
            nameof(Problem),
            domainEvent.ProblemId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
