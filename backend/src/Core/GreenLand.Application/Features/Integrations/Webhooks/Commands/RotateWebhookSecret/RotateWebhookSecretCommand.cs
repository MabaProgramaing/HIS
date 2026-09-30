using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.Webhooks.Commands.RotateWebhookSecret;

/// <param name="SigningSecret">The new secret, returned exactly once. Deliveries are signed with it from now on.</param>
public sealed record RotatedWebhookSecretDto(int SecretVersion, string SigningSecret);

public sealed record RotateWebhookSecretCommand(Guid Id) : ICommand<Result<RotatedWebhookSecretDto>>, IRequirePermission
{
    public string PermissionCode => "integrations:webhooks:write";
}
