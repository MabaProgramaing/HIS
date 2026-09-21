using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.RevokeApiKey;

public sealed record RevokeApiKeyCommand(Guid ClientApplicationId, Guid KeyId, string Reason)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:manage-keys";
}
