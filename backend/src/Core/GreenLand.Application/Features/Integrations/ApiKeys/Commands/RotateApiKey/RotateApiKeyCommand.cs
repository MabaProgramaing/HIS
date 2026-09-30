using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;

namespace GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;

/// <summary>Issues a replacement and lets the old key keep working for a short grace window, so the caller can switch over without an outage.</summary>
public sealed record RotateApiKeyCommand(Guid ClientApplicationId, Guid KeyId, int GraceHours = 24)
    : ICommand<Result<IssuedApiKeyDto>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:manage-keys";
}
