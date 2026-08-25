using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Accounts.DTOs;

namespace GreenLand.Application.Features.Billing.Accounts.Queries.ListAccounts;

public sealed record ListAccountsQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<AccountDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:accounts:read";
}
