using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PettyCash.DTOs;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.ListPettyCashTransactions;

public sealed record ListPettyCashTransactionsQuery(Guid FundId) : IQuery<Result<IReadOnlyList<PettyCashTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:petty-cash:read";
}
