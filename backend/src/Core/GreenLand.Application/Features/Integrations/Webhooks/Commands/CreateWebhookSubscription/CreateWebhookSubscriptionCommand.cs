using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.CreateWebhookSubscription;

/// <param name="SigningSecret">Returned exactly once, here. The receiver needs it to verify signatures; it is never shown again.</param>
public sealed record CreatedWebhookDto(Guid Id, string SigningSecret);

public sealed record CreateWebhookSubscriptionCommand(Guid ClientApplicationId, string Url, string? Description, IReadOnlyList<string> EventTypes)
    : ICommand<Result<CreatedWebhookDto>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
