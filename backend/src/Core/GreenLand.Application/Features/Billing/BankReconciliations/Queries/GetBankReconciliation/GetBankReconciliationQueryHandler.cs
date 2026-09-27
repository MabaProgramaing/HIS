using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankReconciliation;

/// <summary>Computes the standard adjusted-balance reconciliation: <c>AdjustedBankBalance</c> takes
/// the real statement's own ending balance and adds back deposits/transfers the books already show
/// but the bank hasn't cleared yet, and subtracts withdrawals/transfers the books already show but
/// the bank hasn't cleared yet (both "outstanding" -- unmatched -- transactions as of the statement
/// date). <c>BookBalance</c> is the linked GL account's own running balance as of that same date,
/// computed straight from <see cref="JournalEntryLine"/>s rather than trusted from anywhere else,
/// the same "derive, don't store" precedent this session's reporting handlers already follow.
/// <c>Difference</c> should be zero once every real movement is matched -- a nonzero difference
/// means either a data-entry mistake or a bank-only item (a fee, interest) the books don't have yet,
/// which shows up as an unmatched statement line rather than being silently absorbed.</summary>
public sealed class GetBankReconciliationQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetBankReconciliationQuery, Result<BankReconciliationDto>>
{
    public async Task<Result<BankReconciliationDto>> Handle(GetBankReconciliationQuery request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.BankReconciliations.AsNoTracking()
            .Include(r => r.StatementLines).ThenInclude(l => l.Matches)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure<BankReconciliationDto>(Error.NotFound("BankReconciliation.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        var bankAccount = await dbContext.BankAccounts.AsNoTracking().FirstAsync(a => a.Id == reconciliation.BankAccountId, cancellationToken);

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed) && e.EntryDate <= reconciliation.StatementDate)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        // Materialize then aggregate in memory rather than a GroupBy translated to SQL -- the same
        // reasoning behind every other reporting handler's pattern this session (see
        // GetArReconciliationQueryHandler's identical comment).
        var glLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => l.AccountId == bankAccount.GlAccountId && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var bookBalance = glLines.Sum(l => l.BaseCurrencyDebitAmount) - glLines.Sum(l => l.BaseCurrencyCreditAmount);

        var reconciliationIdsForAccount = await dbContext.BankReconciliations.AsNoTracking()
            .Where(r => r.BankAccountId == reconciliation.BankAccountId)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        var lineIdsForAccount = await dbContext.BankStatementLines.AsNoTracking()
            .Where(l => reconciliationIdsForAccount.Contains(l.BankReconciliationId))
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        var matchedTransactionIds = await dbContext.BankStatementLineMatches.AsNoTracking()
            .Where(m => lineIdsForAccount.Contains(m.BankStatementLineId))
            .Select(m => m.BankTransactionId)
            .ToListAsync(cancellationToken);

        var allTransactionsForAccount = await dbContext.BankTransactions.AsNoTracking()
            .Where(t => t.BankAccountId == reconciliation.BankAccountId)
            .ToListAsync(cancellationToken);

        var transactionsById = allTransactionsForAccount.ToDictionary(t => t.Id);

        var unmatchedTransactions = allTransactionsForAccount
            .Where(t => t.TransactionDate <= reconciliation.StatementDate && !matchedTransactionIds.Contains(t.Id))
            .OrderBy(t => t.TransactionDate)
            .ToList();

        var adjustedBankBalance = reconciliation.StatementEndingBalance
            + unmatchedTransactions.Where(t => t.Type is BankTransactionType.Deposit or BankTransactionType.TransferIn).Sum(t => t.Amount)
            - unmatchedTransactions.Where(t => t.Type is BankTransactionType.Withdrawal or BankTransactionType.TransferOut).Sum(t => t.Amount);

        var statementLines = reconciliation.StatementLines
            .OrderBy(l => l.TransactionDate)
            .Select(l =>
            {
                var matches = l.Matches
                    .Select(m => transactionsById.GetValueOrDefault(m.BankTransactionId))
                    .Where(t => t is not null)
                    .Select(t => new MatchedBankTransactionDto(t!.Id, t.Number, t.Type.ToString(), t.Amount))
                    .ToList();
                return new BankStatementLineDto(l.Id, l.TransactionDate, l.Description, l.Amount, l.ReferenceNumber, matches);
            })
            .ToList();

        var canSeeBalances = currentUser.HasPermission(SensitiveFinancialPermissions.ViewBankBalance);

        var dto = new BankReconciliationDto(
            reconciliation.Id, reconciliation.BankAccountId, bankAccount.Code, bankAccount.Name,
            reconciliation.StatementDate, canSeeBalances ? reconciliation.StatementEndingBalance : null, reconciliation.Status.ToString(),
            statementLines,
            unmatchedTransactions.Select(t => new UnmatchedBankTransactionDto(t.Id, t.Number, t.Type.ToString(), t.Amount, t.TransactionDate, t.Description)).ToList(),
            canSeeBalances ? bookBalance : null, canSeeBalances ? adjustedBankBalance : null, canSeeBalances ? adjustedBankBalance - bookBalance : null);

        return Result.Success(dto);
    }
}
