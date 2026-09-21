using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.RequeueWebhookDelivery;

/// <summary>Gives a delivery that ran out of attempts a fresh run -- after the receiver has been fixed.</summary>
public sealed record RequeueWebhookDeliveryCommand(Guid SubscriptionId, Guid DeliveryId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
