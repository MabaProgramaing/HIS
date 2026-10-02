using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookEventTypes;

public sealed record WebhookEventTypeDto(string Type, string Description, string RequiredScope);

public sealed record ListWebhookEventTypesQuery : IQuery<Result<IReadOnlyList<WebhookEventTypeDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:read";
}
