using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;

/// <param name="ApiKey">The full key. Returned exactly once, here, and never retrievable again.</param>
public sealed record IssuedApiKeyDto(Guid KeyId, string KeyPrefix, string ApiKey, DateTimeOffset? ExpiresAt);

public sealed record IssueApiKeyCommand(Guid ClientApplicationId, string? Label, int? ExpiresInDays)
    : ICommand<Result<IssuedApiKeyDto>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:manage-keys";
}
