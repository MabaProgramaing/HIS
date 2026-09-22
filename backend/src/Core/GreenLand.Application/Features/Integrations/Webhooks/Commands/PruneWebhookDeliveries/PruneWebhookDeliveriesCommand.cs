using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.PruneWebhookDeliveries;

/// <summary>Runs the delivery-history cleanup now instead of waiting for the daily run. Safe to repeat.</summary>
public sealed record PruneWebhookDeliveriesCommand : ICommand<Result<WebhookCleanupResult>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
