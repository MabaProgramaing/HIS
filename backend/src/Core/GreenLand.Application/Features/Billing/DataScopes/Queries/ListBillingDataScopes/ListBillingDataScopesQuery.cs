using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.DataScopes.DTOs;

namespace GreenLand.Application.Features.Billing.DataScopes.Queries.ListBillingDataScopes;

/// <summary>Every user with a billing data-scope restriction assigned (spec §60). A user with no row here
/// is unrestricted.</summary>
public sealed record ListBillingDataScopesQuery : IQuery<Result<IReadOnlyList<BillingDataScopeDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:data-scope:manage";
}
