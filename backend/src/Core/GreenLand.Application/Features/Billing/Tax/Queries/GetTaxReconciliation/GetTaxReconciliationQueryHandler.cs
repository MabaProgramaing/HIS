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
        var transactions = await dbContext.TaxTransactions.AsNoTracking()
            .Select(t => new { t.JournalEntryId, t.Direction, t.TaxAmount })
            .ToListAsync(cancellationToken);

        var journalEntryIds = transactions.Select(t => t.JournalEntryId).Distinct().ToList();

        // Materialize the lines and aggregate in memory rather than a GroupBy translated to SQL --
        // the same materialize-then-aggregate pattern every other reporting handler this session
        // already follows (see GetArReconciliationQueryHandler's own remarks).
        var taxJournalEntryLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => journalEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var linesByEntry = taxJournalEntryLines.GroupBy(l => l.JournalEntryId).ToDictionary(g => g.Key, g => g.ToList());

        var subledgerByAccount = new Dictionary<Guid, decimal>();

        foreach (var transaction in transactions)
        {
            var entryLines = linesByEntry[transaction.JournalEntryId];

            // Each tax transaction's Journal Entry has exactly two lines (spec §39 -- Output posts
            // Dr Offset/Cr TaxAccount, Input posts Dr TaxAccount/Cr Offset); the tax account is
            // whichever side matches that transaction's own Direction.
            var taxLine = transaction.Direction == TaxDirection.Output
                ? entryLines.First(l => l.CreditAmount > 0)
                : entryLines.First(l => l.DebitAmount > 0);

            var netContribution = taxLine.DebitAmount - taxLine.CreditAmount;
            subledgerByAccount[taxLine.AccountId] = subledgerByAccount.GetValueOrDefault(taxLine.AccountId) + netContribution;
        }

        var accountIds = subledgerByAccount.Keys.ToList();

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var allLinesForTheseAccounts = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var glByAccount = allLinesForTheseAccounts
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.DebitAmount) - g.Sum(l => l.CreditAmount));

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
