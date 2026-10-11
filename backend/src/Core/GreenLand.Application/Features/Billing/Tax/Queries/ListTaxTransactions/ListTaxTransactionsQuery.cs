using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxTransactions;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListTaxTransactionsQuery(Guid? FiscalPeriodId) : IQuery<Result<IReadOnlyList<TaxTransactionDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:tax-transactions:read";

    public Guid? CompanyId { get; set; }
}
