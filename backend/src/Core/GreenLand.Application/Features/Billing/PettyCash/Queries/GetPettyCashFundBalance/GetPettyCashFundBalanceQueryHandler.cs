using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PettyCash.Queries.GetPettyCashFundBalance;

/// <summary>A fund's cash-on-hand balance is never stored -- it's always derived by summing its own
/// immutable transaction ledger, the same "derive, don't store" rule <c>StockBalance</c> and
/// <see cref="BankAccount"/>'s own balance already follow. <see cref="PettyCashTransactionType.Funding"/>/
/// <see cref="PettyCashTransactionType.Replenishment"/> increase it; <see cref="PettyCashTransactionType.Expense"/>/
/// <see cref="PettyCashTransactionType.Settlement"/> decrease it -- Expense reduces the float
/// immediately even though it hasn't reached the GL yet (imprest system), since the cash really did
/// leave the box.</summary>
public sealed class GetPettyCashFundBalanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPettyCashFundBalanceQuery, Result<decimal>>
{
    public async Task<Result<decimal>> Handle(GetPettyCashFundBalanceQuery request, CancellationToken cancellationToken)
    {
        var balance = await ComputeBalanceAsync(dbContext, request.FundId, cancellationToken);
        return Result.Success(balance);
    }

    internal static async Task<decimal> ComputeBalanceAsync(IApplicationDbContext dbContext, Guid fundId, CancellationToken cancellationToken)
    {
        var transactions = await dbContext.PettyCashTransactions.AsNoTracking()
            .Where(t => t.FundId == fundId)
            .Select(t => new { t.Type, t.Amount })
            .ToListAsync(cancellationToken);

        return transactions.Sum(t => IsInbound(t.Type) ? t.Amount : -t.Amount);
    }

    private static bool IsInbound(PettyCashTransactionType type) =>
        type is PettyCashTransactionType.Funding or PettyCashTransactionType.Replenishment;
}
