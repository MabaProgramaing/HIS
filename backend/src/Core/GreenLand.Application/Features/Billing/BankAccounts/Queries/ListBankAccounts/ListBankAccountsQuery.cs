using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankAccounts.DTOs;

namespace GreenLand.Application.Features.Billing.BankAccounts.Queries.ListBankAccounts;

public sealed record ListBankAccountsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<BankAccountDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-accounts:read";
}
