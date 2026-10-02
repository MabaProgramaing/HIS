using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.UpdateWebhookSubscription;

public sealed record UpdateWebhookSubscriptionCommand(Guid Id, string Url, string? Description, IReadOnlyList<string> EventTypes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
