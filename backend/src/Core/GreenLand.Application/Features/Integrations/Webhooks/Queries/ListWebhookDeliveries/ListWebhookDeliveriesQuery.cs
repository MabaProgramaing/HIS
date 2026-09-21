using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookDeliveries;

/// <summary>The payload is deliberately not included: the list is for seeing what happened, not for re-reading business data.</summary>
public sealed record WebhookDeliveryDto(
    Guid Id, Guid EventId, string EventType, string Status, int Attempts, DateTimeOffset NextAttemptAt,
    DateTimeOffset? LastAttemptAt, DateTimeOffset? DeliveredAt, int? LastStatusCode, string? LastError);

public sealed record ListWebhookDeliveriesQuery(Guid SubscriptionId, int Limit = 50)
    : IQuery<Result<IReadOnlyList<WebhookDeliveryDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:read";
}
