using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookSubscriptions;

public sealed record WebhookSubscriptionDto(
    Guid Id, Guid ClientApplicationId, string ApplicationName, string Url, string? Description, bool IsActive,
    IReadOnlyList<string> EventTypes, int SecretVersion, int Pending, int Delivered, int Failed, DateTimeOffset? LastDeliveredAt);

public sealed record ListWebhookSubscriptionsQuery : IQuery<Result<IReadOnlyList<WebhookSubscriptionDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:read";
}
