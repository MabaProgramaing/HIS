using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookSubscriptions;

public sealed class ListWebhookSubscriptionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWebhookSubscriptionsQuery, Result<IReadOnlyList<WebhookSubscriptionDto>>>
{
    public async Task<Result<IReadOnlyList<WebhookSubscriptionDto>>> Handle(
        ListWebhookSubscriptionsQuery request, CancellationToken cancellationToken)
    {
        var subscriptions = await dbContext.WebhookSubscriptions.AsNoTracking().ToListAsync(cancellationToken);
        var applications = await dbContext.ClientApplications.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Name, cancellationToken);

        var counts = await dbContext.WebhookDeliveries.AsNoTracking()
            .GroupBy(d => new { d.WebhookSubscriptionId, d.Status })
            .Select(g => new { g.Key.WebhookSubscriptionId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Client-side: the SQLite test fixture cannot MAX a DateTimeOffset column.
        var lastDelivered = (await dbContext.WebhookDeliveries.AsNoTracking()
                .Where(d => d.Status == WebhookDeliveryStatus.Delivered)
                .Select(d => new { d.WebhookSubscriptionId, d.DeliveredAt })
                .ToListAsync(cancellationToken))
            .GroupBy(d => d.WebhookSubscriptionId)
            .ToDictionary(g => g.Key, g => g.Max(d => d.DeliveredAt));

        int CountOf(Guid id, WebhookDeliveryStatus status) =>
            counts.FirstOrDefault(c => c.WebhookSubscriptionId == id && c.Status == status)?.Count ?? 0;

        var result = subscriptions
            .OrderBy(s => applications.GetValueOrDefault(s.ClientApplicationId), StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Url, StringComparer.OrdinalIgnoreCase)
            .Select(s => new WebhookSubscriptionDto(
                s.Id, s.ClientApplicationId, applications.GetValueOrDefault(s.ClientApplicationId) ?? "(deleted)", s.Url, s.Description,
                s.IsActive, s.EventTypes, s.SecretVersion,
                CountOf(s.Id, WebhookDeliveryStatus.Pending), CountOf(s.Id, WebhookDeliveryStatus.Delivered), CountOf(s.Id, WebhookDeliveryStatus.Failed),
                lastDelivered.GetValueOrDefault(s.Id)))
            .ToList();

        return Result.Success<IReadOnlyList<WebhookSubscriptionDto>>(result);
    }
}
