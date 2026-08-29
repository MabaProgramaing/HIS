using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports;

/// <summary>Shared by every Financial Statement query (Trial Balance, Balance Sheet, Income
/// Statement -- spec §6): each one is really just this same per-account, cumulative activity,
/// filtered or resigned differently for its own presentation. <see cref="ComputeAsync"/> scopes to
/// the selected period's own fiscal year (correct for temporary Revenue/Expense accounts, which
/// reset every year); <see cref="ComputeSinceInceptionAsync"/> scopes across every fiscal year up
/// through the selected period instead (correct for permanent Asset/Liability/Equity accounts, which
/// carry forward regardless of the fiscal-year boundary -- currently used by Balance Sheet; Trial
/// Balance and Statement of Changes in Equity still use the fiscal-year-scoped figure for their own
/// permanent-account lines, a known, not-yet-addressed gap the same shape as this one was).
/// Materializes journal entries and lines separately, then aggregates by account in memory, rather
/// than a single EF query -- the natural shape here would need a `GroupBy` across a filtered subset
/// of <see cref="JournalEntryLine"/> joined back to <see cref="JournalEntry"/> for the status/period
/// filter, exactly the kind of shape this project has already been burned by mistranslating once
/// (see <c>ListSalesInvoicesQueryHandler</c>'s history). There's no query left for EF to
/// mistranslate once materialization has already happened.</summary>
internal static class PeriodToDateActivity
{
    public sealed record AccountTotals(Guid AccountId, decimal TotalDebit, decimal TotalCredit);

    public sealed record Result(FiscalYear FiscalYear, FiscalPeriod Period, IReadOnlyList<AccountTotals> Totals);

    /// <summary>Just the period/entry resolution half of <see cref="ComputeAsync"/>, for a consumer
    /// (Cash Flow Statement) that needs the same "which entries count as period-to-date activity"
    /// answer but a different shape of aggregation over their lines than per-account totals.</summary>
    public sealed record PeriodResolution(FiscalYear FiscalYear, FiscalPeriod Period, IReadOnlyList<Guid> PostedEntryIds);

    /// <summary>Null means the fiscal period wasn't found -- callers translate that into their own
    /// error code (e.g. "TrialBalance.PeriodNotFound" vs. "BalanceSheet.PeriodNotFound") since each
    /// query owns its own error vocabulary.</summary>
    public static async Task<PeriodResolution?> ResolvePeriodAsync(IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var targetPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == fiscalPeriodId, cancellationToken);

        if (targetPeriod is null)
            return null;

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

        return new PeriodResolution(fiscalYear, targetPeriod, postedEntryIds);
    }

    public static async Task<Result?> ComputeAsync(IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var resolution = await ResolvePeriodAsync(dbContext, fiscalPeriodId, cancellationToken);

        if (resolution is null)
            return null;

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => resolution.PostedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var totals = lines
            .GroupBy(l => l.AccountId)
            .Select(g => new AccountTotals(g.Key, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();

        return new Result(resolution.FiscalYear, resolution.Period, totals);
    }

    /// <summary>The permanent-account counterpart to <see cref="ComputeAsync"/>: cumulative across
    /// every fiscal period in <b>any</b> fiscal year that ended on or before the selected period,
    /// not just periods within the selected period's own fiscal year. Correct for Asset/Liability/
    /// Equity accounts, which carry forward regardless of the fiscal-year boundary (the same
    /// reasoning behind Cash Flow Statement's own <c>BeginningCash</c> fix); wrong for Revenue/
    /// Expense, which must still use <see cref="ComputeAsync"/>'s own fiscal-year-scoped figure
    /// since those reset every year (formally, once <c>CloseFiscalYearCommand</c> posts its real
    /// Closing Journal Entry -- informally, by convention, even before that happens).</summary>
    public static async Task<Result?> ComputeSinceInceptionAsync(IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var targetPeriod = await dbContext.FiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == fiscalPeriodId, cancellationToken);

        if (targetPeriod is null)
            return null;

        var fiscalYear = await dbContext.FiscalYears.AsNoTracking()
            .FirstAsync(y => y.Id == targetPeriod.FiscalYearId, cancellationToken);

        var periodIdsThroughSelected = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.EndDate <= targetPeriod.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var postedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => periodIdsThroughSelected.Contains(e.FiscalPeriodId)
                && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => postedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var totals = lines
            .GroupBy(l => l.AccountId)
            .Select(g => new AccountTotals(g.Key, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();

        return new Result(fiscalYear, targetPeriod, totals);
    }
}
