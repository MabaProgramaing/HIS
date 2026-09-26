using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxTransactions;

public sealed record ListTaxTransactionsQuery(Guid? FiscalPeriodId) : IQuery<Result<IReadOnlyList<TaxTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-transactions:read";
}
