using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Referrals.EventHandlers;

public sealed class ReferralStatusChangedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ReferralStatusChangedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ReferralStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var summary = $"Referral status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}";

        if (!string.IsNullOrWhiteSpace(domainEvent.Outcome))
            summary += $" ({domainEvent.Outcome})";

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ReferralStatusChanged,
            dateTimeProvider.UtcNow,
            summary,
            nameof(Referral),
            domainEvent.ReferralId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
