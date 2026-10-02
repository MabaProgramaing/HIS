using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.SendTestWebhook;

/// <summary>Queues a <c>webhook.ping</c> to one endpoint so its owner can check the address and the signature check work.</summary>
public sealed record SendTestWebhookCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
