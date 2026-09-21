using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookDeliveries;

public sealed class ListWebhookDeliveriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWebhookDeliveriesQuery, Result<IReadOnlyList<WebhookDeliveryDto>>>
{
    public async Task<Result<IReadOnlyList<WebhookDeliveryDto>>> Handle(ListWebhookDeliveriesQuery request, CancellationToken cancellationToken)
    {
        // Newest first by Id (time-ordered GUID v7): the SQLite test fixture cannot ORDER BY a DateTimeOffset column.
        var deliveries = await dbContext.WebhookDeliveries.AsNoTracking()
            .Where(d => d.WebhookSubscriptionId == request.SubscriptionId)
            .OrderByDescending(d => d.Id)
            .Take(Math.Clamp(request.Limit, 1, 200))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WebhookDeliveryDto>>(deliveries
            .Select(d => new WebhookDeliveryDto(
                d.Id, d.EventId, d.EventType, d.Status.ToString(), d.Attempts, d.NextAttemptAt, d.LastAttemptAt, d.DeliveredAt,
                d.LastStatusCode, d.LastError))
            .ToList());
    }
}
