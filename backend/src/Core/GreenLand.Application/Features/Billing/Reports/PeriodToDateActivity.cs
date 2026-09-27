using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports;

/// <summary>Shared by every Financial Statement query (Trial Balance, Balance Sheet, Income
/// Statement, Cash Flow Statement, Statement of Changes in Equity -- spec §6): each one is really
/// just this same per-account, cumulative activity, scoped or resigned differently for its own
/// presentation. <see cref="ComputeAsync"/> scopes to the selected period's own fiscal year (correct
/// for temporary Revenue/Expense accounts, and for a report -- like Trial Balance -- that must apply
/// one uniform scope across every account type or its own debit-equals-credit check would break);
/// <see cref="ComputeSinceInceptionAsync"/> scopes across every fiscal year up through the selected
/// period instead (correct for a point-in-time report's own permanent Asset/Liability/Equity lines,
/// which carry forward regardless of the fiscal-year boundary -- used by Balance Sheet, and by Trial
/// Balance uniformly since it needs every account, permanent or temporary, over that same wider
/// window to keep its own totals meaningful); <see cref="ComputeTotalsBeforeDateAsync"/> is the
/// building block for a real per-account (or per-account-type) beginning balance carried into one
/// specific fiscal year, for a "changes during the year" report that still needs a real starting
/// point (Cash Flow Statement's own `BeginningCash`, Statement of Changes in Equity's own
/// `BeginningBalance` per Equity account) rather than the stored opening balance spec §5 never
/// otherwise needs, since everything here is derived live from full journal entry history instead.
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

    /// <summary>Per-account totals split by the company and trading partner the lines were posted with.</summary>
    public sealed record CompanyAccountTotals(Guid AccountId, Guid? CompanyId, Guid? PartnerId, decimal TotalDebit, decimal TotalCredit);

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

    /// <param name="companyId">One group company's own books (spec §47); null for everything posted.</param>
    public static async Task<Result?> ComputeAsync(
        IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken, Guid? companyId = null)
    {
        var resolution = await ResolvePeriodAsync(dbContext, fiscalPeriodId, cancellationToken);

        if (resolution is null)
            return null;

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => resolution.PostedEntryIds.Contains(l.JournalEntryId) && (companyId == null || l.CompanyId == companyId))
            .ToListAsync(cancellationToken);

        var totals = lines
            .GroupBy(l => l.AccountId)
            .Select(g => new AccountTotals(g.Key, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();

        return new Result(resolution.FiscalYear, resolution.Period, totals);
    }

    /// <summary><see cref="ComputeAsync"/>'s fiscal-year-to-date scope, kept apart by company and trading partner -- what a
    /// year-end close needs to close each company's own books (spec §47) without undoing what consolidation eliminates.</summary>
    public static async Task<IReadOnlyList<CompanyAccountTotals>?> ComputeByCompanyAsync(
        IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var resolution = await ResolvePeriodAsync(dbContext, fiscalPeriodId, cancellationToken);

        if (resolution is null)
            return null;

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => resolution.PostedEntryIds.Contains(l.JournalEntryId))
            .Select(l => new { l.AccountId, l.CompanyId, l.IntercompanyPartnerId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        return lines
            .GroupBy(l => (l.AccountId, l.CompanyId, l.IntercompanyPartnerId))
            .Select(g => new CompanyAccountTotals(
                g.Key.AccountId, g.Key.CompanyId, g.Key.IntercompanyPartnerId, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();
    }

    /// <summary>The permanent-account counterpart to <see cref="ComputeAsync"/>: cumulative across
    /// every fiscal period in <b>any</b> fiscal year that ended on or before the selected period,
    /// not just periods within the selected period's own fiscal year. Correct for Asset/Liability/
    /// Equity accounts, which carry forward regardless of the fiscal-year boundary (the same
    /// reasoning behind Cash Flow Statement's own <c>BeginningCash</c> fix); wrong for Revenue/
    /// Expense, which must still use <see cref="ComputeAsync"/>'s own fiscal-year-scoped figure
    /// since those reset every year (formally, once <c>CloseFiscalYearCommand</c> posts its real
    /// Closing Journal Entry -- informally, by convention, even before that happens).</summary>
    public static async Task<Result?> ComputeSinceInceptionAsync(
        IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken, Guid? companyId = null)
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
            .Where(l => postedEntryIds.Contains(l.JournalEntryId) && (companyId == null || l.CompanyId == companyId))
            .ToListAsync(cancellationToken);

        var totals = lines
            .GroupBy(l => l.AccountId)
            .Select(g => new AccountTotals(g.Key, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();

        return new Result(fiscalYear, targetPeriod, totals);
    }

    /// <summary>Per-account totals across every fiscal period (any fiscal year) that ended strictly
    /// before <paramref name="beforeDate"/> -- the "opening balance as of a boundary" building block
    /// <see cref="ComputeSinceInceptionAsync"/> itself doesn't provide, since that one is always
    /// anchored to a real fiscal period rather than an arbitrary date. Used for a real per-account
    /// beginning balance carried into a fiscal year (Cash Flow Statement's own <c>BeginningCash</c>,
    /// Statement of Changes in Equity's own beginning balance per Equity account) rather than the
    /// hardcoded zero either used before this method existed. Empty when nothing predates
    /// <paramref name="beforeDate"/> at all -- the same zero result those two callers already had.</summary>
    public static async Task<IReadOnlyList<AccountTotals>> ComputeTotalsBeforeDateAsync(
        IApplicationDbContext dbContext, DateOnly beforeDate, CancellationToken cancellationToken, Guid? companyId = null)
    {
        var priorPeriodIds = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.EndDate < beforeDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        if (priorPeriodIds.Count == 0)
            return [];

        var priorEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => priorPeriodIds.Contains(e.FiscalPeriodId)
                && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        if (priorEntryIds.Count == 0)
            return [];

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => priorEntryIds.Contains(l.JournalEntryId) && (companyId == null || l.CompanyId == companyId))
            .ToListAsync(cancellationToken);

        return lines
            .GroupBy(l => l.AccountId)
            .Select(g => new AccountTotals(g.Key, g.Sum(l => l.BaseCurrencyDebitAmount), g.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToList();
    }
}
