using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;

namespace GreenLand.Application.Features.Emr.Referrals.EventHandlers;

public sealed class ReferralCreatedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<ReferralCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ReferralCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var timelineEvent = ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.ReferralCreated,
            dateTimeProvider.UtcNow,
            new TimelineSummary("referralCreated", $"Referral created: {domainEvent.Specialty} ({domainEvent.Urgency})", Text: new Dictionary<string, string?> { ["specialty"] = domainEvent.Specialty }, Enums: new Dictionary<string, string?> { ["urgency"] = domainEvent.Urgency.ToString() }),
            nameof(Referral),
            domainEvent.ReferralId);

        dbContext.ClinicalTimelineEvents.Add(timelineEvent);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
