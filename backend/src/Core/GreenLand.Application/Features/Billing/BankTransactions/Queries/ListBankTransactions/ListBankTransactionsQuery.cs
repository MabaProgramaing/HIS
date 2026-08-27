using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankTransactions.DTOs;

namespace GreenLand.Application.Features.Billing.BankTransactions.Queries.ListBankTransactions;

public sealed record ListBankTransactionsQuery(Guid BankAccountId) : IQuery<Result<IReadOnlyList<BankTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-transactions:read";
}
