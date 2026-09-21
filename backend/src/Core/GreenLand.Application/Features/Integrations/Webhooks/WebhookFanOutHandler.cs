using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks;

/// <summary>
/// Turns a Billing integration event into one queued delivery per interested subscription. Runs inside the
/// transaction that made the business change, so an invoice that posts always leaves its deliveries behind and
/// one that rolls back leaves none. It only queues -- the actual HTTP call happens later in the background, so a
/// slow or dead receiver can never hold up posting an invoice.
///
/// An application is only told about data its scopes let it read, and only while it is active; taking a scope
/// away stops the matching webhooks at once.
/// </summary>
public sealed class WebhookFanOutHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : INotificationHandler<IntegrationEventNotification>
{
    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var integrationEvent = notification.Event;

        if (WebhookEventTypes.Find(integrationEvent.EventType) is not { } definition)
            return;

        var subscriptions = (await dbContext.WebhookSubscriptions.AsNoTracking()
                .Where(s => s.IsActive)
                .ToListAsync(cancellationToken))
            .Where(s => s.Wants(integrationEvent.EventType))
            .ToList();

        if (subscriptions.Count == 0)
            return;

        var applicationIds = subscriptions.Select(s => s.ClientApplicationId).Distinct().ToList();
        var applications = await dbContext.ClientApplications.AsNoTracking()
            .Where(a => applicationIds.Contains(a.Id) && a.IsActive)
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var body = WebhookDispatcher.BuildBody(
            integrationEvent.EventId, integrationEvent.EventType, integrationEvent.OccurredAt, integrationEvent.Payload);
        var now = dateTimeProvider.UtcNow;

        foreach (var subscription in subscriptions)
        {
            if (!applications.TryGetValue(subscription.ClientApplicationId, out var application)
                || !application.Scopes.Contains(definition.RequiredScope))
                continue;

            dbContext.WebhookDeliveries.Add(
                WebhookDelivery.Queue(subscription.Id, integrationEvent.EventId, integrationEvent.EventType, body, now));
        }

        // The event was raised while a save was completing, so what is added here is not yet in the database.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
