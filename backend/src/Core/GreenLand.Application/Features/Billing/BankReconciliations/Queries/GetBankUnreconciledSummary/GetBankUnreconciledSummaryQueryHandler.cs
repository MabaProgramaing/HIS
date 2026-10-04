using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankUnreconciledSummary;

public sealed class GetBankUnreconciledSummaryQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetBankUnreconciledSummaryQuery, Result<BankUnreconciledSummaryDto>>
{
    public async Task<Result<BankUnreconciledSummaryDto>> Handle(GetBankUnreconciledSummaryQuery request, CancellationToken cancellationToken)
    {
        var canSeeBalances = currentUser.HasPermission(SensitiveFinancialPermissions.ViewBankBalance);
        var bankAccounts = await dbContext.BankAccounts.AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => new { a.Id, a.Code, a.Name })
            .ToListAsync(cancellationToken);

        var matchedTransactionIds = await dbContext.BankStatementLineMatches.AsNoTracking()
            .Select(m => m.BankTransactionId)
            .ToListAsync(cancellationToken);

        var bankAccountIds = bankAccounts.Select(a => a.Id).ToList();

        // Materialize then aggregate in memory -- the same established reasoning every reporting
        // handler in this codebase follows rather than a GroupBy translated to SQL.
        var transactions = await dbContext.BankTransactions.AsNoTracking()
            .Where(t => bankAccountIds.Contains(t.BankAccountId) && !matchedTransactionIds.Contains(t.Id))
            .Select(t => new { t.BankAccountId, t.Type, t.Amount })
            .ToListAsync(cancellationToken);

        var accounts = bankAccounts
            .Select(a =>
            {
                var unmatched = transactions.Where(t => t.BankAccountId == a.Id).ToList();
                var amount = unmatched.Where(t => t.Type is BankTransactionType.Deposit or BankTransactionType.TransferIn).Sum(t => t.Amount)
                    - unmatched.Where(t => t.Type is BankTransactionType.Withdrawal or BankTransactionType.TransferOut).Sum(t => t.Amount);
                return new BankAccountUnreconciledDto(a.Id, a.Code, a.Name, unmatched.Count, canSeeBalances ? amount : null);
            })
            .Where(a => a.UnmatchedTransactionCount > 0)
            .OrderBy(a => a.BankAccountCode)
            .ToList();

        var dto = new BankUnreconciledSummaryDto(
            accounts, accounts.Sum(a => a.UnmatchedTransactionCount), canSeeBalances ? accounts.Sum(a => a.UnmatchedAmount) : null);

        return Result.Success(dto);
    }
}
