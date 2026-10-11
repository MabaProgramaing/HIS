using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankAccounts.DTOs;

namespace GreenLand.Application.Features.Billing.BankAccounts.Queries.ListBankAccounts;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListBankAccountsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<BankAccountDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:bank-accounts:read";

    public Guid? CompanyId { get; set; }
}
