using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.SetWebhookSubscriptionActive;

/// <summary>Switching a webhook off stops new deliveries at once; ones already queued are parked, not lost.</summary>
public sealed record SetWebhookSubscriptionActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
