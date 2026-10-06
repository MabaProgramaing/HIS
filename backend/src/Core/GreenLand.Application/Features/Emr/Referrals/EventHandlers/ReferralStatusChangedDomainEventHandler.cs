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

        var statusEnums = new Dictionary<string, string?> { ["previous"] = domainEvent.PreviousStatus.ToString(), ["next"] = domainEvent.NewStatus.ToString() };
        var summary = string.IsNullOrWhiteSpace(domainEvent.Outcome)
            ? new TimelineSummary("referralStatusChanged", $"Referral status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus}", Enums: statusEnums)
            : new TimelineSummary("referralStatusChangedWithOutcome", $"Referral status changed: {domainEvent.PreviousStatus} → {domainEvent.NewStatus} ({domainEvent.Outcome})", Text: new Dictionary<string, string?> { ["outcome"] = domainEvent.Outcome }, Enums: statusEnums);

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
