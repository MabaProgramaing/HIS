using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListClientApplications;

/// <summary>Never carries a secret or a hash -- only what a person needs to recognise and manage a key.</summary>
public sealed record ApiKeySummaryDto(
    Guid Id, string KeyPrefix, string? Label, DateTimeOffset IssuedAt, DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt, string? RevokedReason, DateTimeOffset? LastUsedAt, string Status);

public sealed record ClientApplicationDto(
    Guid Id, string Name, string? Description, bool IsActive, IReadOnlyList<string> Scopes, IReadOnlyList<ApiKeySummaryDto> Keys,
    IReadOnlyList<string> AllowedIpRanges, int? RateLimitPerMinute);

public sealed record ListClientApplicationsQuery : IQuery<Result<IReadOnlyList<ClientApplicationDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:read";
}
