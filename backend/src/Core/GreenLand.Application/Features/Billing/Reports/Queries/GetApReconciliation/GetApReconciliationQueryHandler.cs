using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetApReconciliation;

public sealed class GetApReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetApReconciliationQuery, Result<ApReconciliationDto>>
{
    public async Task<Result<ApReconciliationDto>> Handle(GetApReconciliationQuery request, CancellationToken cancellationToken)
    {
        var invoices = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid)
            .Select(i => new { i.PayableAccountId, Balance = i.Amount - i.AmountPaid - i.AmountCredited })
            .ToListAsync(cancellationToken);

        var subledgerByAccount = invoices
            .GroupBy(i => i.PayableAccountId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Balance));

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var accountIds = subledgerByAccount.Keys.ToList();

        // Materialized and aggregated in memory rather than a GroupBy translated to SQL -- same
        // reasoning as GetArReconciliationQueryHandler's identical pattern.
        var journalEntryLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        // Accounts Payable is credit-normal -- Credit minus Debit is what makes a healthy payable
        // balance come out positive, matching PurchaseInvoice.Balance's own sign convention (the
        // opposite of the AR side's Debit-minus-Credit for its debit-normal Receivable account).
        var glByAccount = journalEntryLines
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BaseCurrencyCreditAmount) - g.Sum(l => l.BaseCurrencyDebitAmount));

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

        var dto = new ApReconciliationDto(
            lines, lines.Sum(l => l.SubledgerBalance), lines.Sum(l => l.GlBalance), lines.Sum(l => l.Difference));

        return Result.Success(dto);
    }
}
