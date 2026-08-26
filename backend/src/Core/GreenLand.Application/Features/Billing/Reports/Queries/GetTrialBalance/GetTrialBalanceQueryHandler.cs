using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;

/// <summary>Materializes journal entries and lines separately, then aggregates by account in
/// memory -- the same reason <c>ListCustomerPaymentsQueryHandler</c> does this rather than a single
/// EF query: the natural query here would need a `GroupBy` across a filtered subset of
/// <see cref="JournalEntryLine"/> joined back to <see cref="JournalEntry"/> for the status/period
/// filter, exactly the kind of shape this project has already been burned by mistranslating once
/// (see <c>ListSalesInvoicesQueryHandler</c>'s history). There's no query left for EF to
/// mistranslate once materialization has already happened.</summary>
public sealed class GetTrialBalanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTrialBalanceQuery, Result<TrialBalanceDto>>
{
    public async Task<Result<TrialBalanceDto>> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        var targetPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (targetPeriod is null)
            return Result.Failure<TrialBalanceDto>(Error.NotFound("TrialBalance.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var fiscalYear = await dbContext.FiscalYears.AsNoTracking()
            .FirstAsync(y => y.Id == targetPeriod.FiscalYearId, cancellationToken);

        var periodIdsInYearToDate = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == targetPeriod.FiscalYearId && p.EndDate <= targetPeriod.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var postedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => periodIdsInYearToDate.Contains(e.FiscalPeriodId)
                && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => postedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var totalsByAccountId = lines
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => totalsByAccountId.Keys.Contains(a.Id))
            .ToListAsync(cancellationToken);

        var accountLines = accounts
            .Select(a =>
            {
                var (debit, credit) = totalsByAccountId[a.Id];

                return new TrialBalanceLineDto(
                    a.Id, a.Code, a.Name, a.Type.ToString(), a.NormalBalance.ToString(), debit, credit, debit - credit);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var dto = new TrialBalanceDto(
            fiscalYear.Id, fiscalYear.Name, targetPeriod.Id, targetPeriod.Name,
            accountLines, accountLines.Sum(l => l.TotalDebit), accountLines.Sum(l => l.TotalCredit));

        return Result.Success(dto);
    }
}
