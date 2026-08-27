using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;

public sealed class GetArReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetArReconciliationQuery, Result<ArReconciliationDto>>
{
    public async Task<Result<ArReconciliationDto>> Handle(GetArReconciliationQuery request, CancellationToken cancellationToken)
    {
        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid)
            .Select(i => new { i.ReceivableAccountId, Balance = i.Amount - i.AmountPaid - i.AmountCredited })
            .ToListAsync(cancellationToken);

        var subledgerByAccount = invoices
            .GroupBy(i => i.ReceivableAccountId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Balance));

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var accountIds = subledgerByAccount.Keys.ToList();

        // Materialize the lines and aggregate in memory rather than a GroupBy translated to SQL --
        // this project has already been burned once by EF mistranslating a GroupBy-shaped query
        // (see ListSalesInvoicesQueryHandler's history), the same reasoning behind every other
        // reporting handler's materialize-then-aggregate pattern this session.
        var journalEntryLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var glByAccount = journalEntryLines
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

        var dto = new ArReconciliationDto(
            lines, lines.Sum(l => l.SubledgerBalance), lines.Sum(l => l.GlBalance), lines.Sum(l => l.Difference));

        return Result.Success(dto);
    }
}
