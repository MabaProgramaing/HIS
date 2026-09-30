using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListGrantableScopes;

public sealed record GrantableScopeDto(string Code, string Description);

public sealed record ListGrantableScopesQuery : IQuery<Result<IReadOnlyList<GrantableScopeDto>>>, IRequirePermission
{
    public string PermissionCode => "integrations:client-applications:read";
}
