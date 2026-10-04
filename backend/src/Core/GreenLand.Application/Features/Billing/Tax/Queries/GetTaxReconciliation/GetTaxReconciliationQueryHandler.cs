using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Application.Features.Billing.Tax.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;

public sealed class GetTaxReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTaxReconciliationQuery, Result<TaxReconciliationDto>>
{
    public async Task<Result<TaxReconciliationDto>> Handle(GetTaxReconciliationQuery request, CancellationToken cancellationToken)
    {
        // A transaction whose entry was reversed (a voided invoice) is no longer a live tax event: its
        // entry and the reversal net to zero on the GL side, so it must drop out of the subledger too.
        // Materialized and aggregated in memory, the same pattern every other reporting handler here
        // follows (see GetArReconciliationQueryHandler's own remarks).
        var transactions = await dbContext.TaxTransactions.AsNoTracking()
            .Join(dbContext.JournalEntries.AsNoTracking(), t => t.JournalEntryId, e => e.Id, (t, e) => new { t.TaxAccountId, t.Direction, t.TaxAmount, e.Status })
            .Where(t => t.Status != JournalEntryStatus.Reversed)
            .ToListAsync(cancellationToken);

        var subledgerByAccount = new Dictionary<Guid, decimal>();

        foreach (var transaction in transactions)
        {
            // Output tax is a liability (credit balance), input tax an asset (debit balance).
            var netContribution = transaction.Direction == TaxDirection.Output ? -transaction.TaxAmount : transaction.TaxAmount;
            subledgerByAccount[transaction.TaxAccountId] = subledgerByAccount.GetValueOrDefault(transaction.TaxAccountId) + netContribution;
        }

        var accountIds = subledgerByAccount.Keys.ToList();

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var allLinesForTheseAccounts = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        // Base currency on both sides: tax transactions record base-currency tax, and a foreign-currency invoice's tax line
        // carries its own currency's amount alongside the base equivalent.
        var glByAccount = allLinesForTheseAccounts
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BaseCurrencyDebitAmount) - g.Sum(l => l.BaseCurrencyCreditAmount));

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var lines = accountIds
            .Select(accountId =>
            {
                var account = accountsById[accountId];
                var subledgerBalance = subledgerByAccount[accountId];
                var glBalance = glByAccount.GetValueOrDefault(accountId);
                return new AccountReconciliationLineDto(account.Id, account.Code, account.Name, subledgerBalance, glBalance, subledgerBalance - glBalance);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var dto = new TaxReconciliationDto(
            lines, lines.Sum(l => l.SubledgerBalance), lines.Sum(l => l.GlBalance), lines.Sum(l => l.Difference));

        return Result.Success(dto);
    }
}
