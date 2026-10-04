using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Intercompany;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>A column of the worksheet: one company, or (null id) lines posted without a company.</summary>
public sealed record ConsolidationColumnDto(Guid? CompanyId, string Code, string Name);

/// <param name="Balances">Debit-minus-credit per column, in the order of <see cref="ConsolidationDto.Columns"/>.</param>
/// <param name="Eliminations">What consolidation takes out: the negative of every line whose company and trading
/// partner are both group companies.</param>
public sealed record ConsolidationLineDto(
    Guid AccountId, string AccountCode, string AccountName, AccountType AccountType,
    IReadOnlyList<decimal> Balances, decimal Eliminations, decimal Consolidated);

/// <summary>Headline figures for one column: revenue, expenses and net income for the fiscal year to date; assets,
/// liabilities and equity as at the period end. All shown with their natural sign.</summary>
public sealed record ConsolidationSummaryDto(
    string Column, decimal Revenue, decimal Expenses, decimal NetIncome, decimal Assets, decimal Liabilities, decimal Equity);

public sealed record ConsolidationDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<ConsolidationColumnDto> Columns,
    IReadOnlyList<ConsolidationLineDto> Lines,
    IReadOnlyList<ConsolidationSummaryDto> Summaries,
    decimal EliminationsNet);

/// <param name="CompanyA">Ordered by code, so each pair appears once.</param>
/// <param name="BalanceSheetA">A's debit-minus-credit on balance-sheet accounts with partner B -- what B owes A, net.</param>
/// <param name="BalanceSheetB">B's debit-minus-credit on balance-sheet accounts with partner A. Matched books make the
/// two cancel out.</param>
/// <param name="ProfitAndLossA">A's debit-minus-credit on revenue/expense accounts with partner B for the fiscal year.</param>
public sealed record IntercompanyReconciliationLineDto(
    Guid CompanyAId, string CompanyA, Guid CompanyBId, string CompanyB,
    decimal BalanceSheetA, decimal BalanceSheetB, decimal BalanceSheetDifference,
    decimal ProfitAndLossA, decimal ProfitAndLossB, decimal ProfitAndLossDifference);

public sealed record IntercompanyReconciliationDto(
    Guid FiscalPeriodId, string FiscalPeriodName, IReadOnlyList<IntercompanyReconciliationLineDto> Lines, decimal TotalDifference);

// ---- Shared ledger read --------------------------------------------------------------------------

/// <summary>
/// The posted ledger through a fiscal period, the two ways a group report needs it: since inception (balance-sheet
/// accounts carry forward across years) and fiscal year to date (revenue/expense reset each year) -- the same scopes the
/// entity statements use. Base-currency amounts only.
/// </summary>
internal static class GroupLedger
{
    public sealed record Line(Guid AccountId, Guid? CompanyId, Guid? PartnerId, decimal Net);

    public sealed record Snapshot(FiscalYear FiscalYear, FiscalPeriod Period, IReadOnlyList<Line> SinceInception, IReadOnlyList<Line> YearToDate);

    public static async Task<Snapshot?> LoadAsync(IApplicationDbContext dbContext, Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var period = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == fiscalPeriodId, cancellationToken);

        if (period is null)
            return null;

        var fiscalYear = await dbContext.FiscalYears.AsNoTracking().FirstAsync(y => y.Id == period.FiscalYearId, cancellationToken);

        var periods = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.EndDate <= period.EndDate)
            .Select(p => new { p.Id, p.FiscalYearId })
            .ToListAsync(cancellationToken);
        var periodIds = periods.Select(p => p.Id).ToList();
        var yearPeriodIds = periods.Where(p => p.FiscalYearId == fiscalYear.Id).Select(p => p.Id).ToHashSet();

        var entries = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => periodIds.Contains(e.FiscalPeriodId) && (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed))
            .Select(e => new { e.Id, e.FiscalPeriodId })
            .ToListAsync(cancellationToken);
        var entryIds = entries.Select(e => e.Id).ToList();
        var yearEntryIds = entries.Where(e => yearPeriodIds.Contains(e.FiscalPeriodId)).Select(e => e.Id).ToHashSet();

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => entryIds.Contains(l.JournalEntryId))
            .Select(l => new { l.JournalEntryId, l.AccountId, l.CompanyId, l.IntercompanyPartnerId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        var all = lines.Select(l => new Line(l.AccountId, l.CompanyId, l.IntercompanyPartnerId, l.BaseCurrencyDebitAmount - l.BaseCurrencyCreditAmount)).ToList();
        var ytd = lines.Where(l => yearEntryIds.Contains(l.JournalEntryId))
            .Select(l => new Line(l.AccountId, l.CompanyId, l.IntercompanyPartnerId, l.BaseCurrencyDebitAmount - l.BaseCurrencyCreditAmount)).ToList();

        return new Snapshot(fiscalYear, period, all, ytd);
    }

    public static bool IsIntercompany(Line line) => line.CompanyId is not null && line.PartnerId is not null;
}

// ---- Consolidation worksheet ---------------------------------------------------------------------

/// <summary>
/// Spec §50 Consolidation: the group's trial balance by company, the intercompany eliminations and the consolidated
/// result, plus consolidated income-statement and balance-sheet headlines. Every company of the group shares one base
/// currency, so no currency translation is needed; eliminations are computed, not posted -- each company's own books
/// stay exactly as posted, as a consolidation worksheet should leave them. A line whose company and trading partner are
/// both group companies is eliminated in full: the due-from/due-to balances and the intercompany revenue and expense.
/// </summary>
public sealed record GetConsolidationQuery(Guid FiscalPeriodId) : IQuery<Result<ConsolidationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:read";
}

public sealed class GetConsolidationQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<GetConsolidationQuery, Result<ConsolidationDto>>
{
    public async Task<Result<ConsolidationDto>> Handle(GetConsolidationQuery request, CancellationToken cancellationToken)
    {
        var ledger = await GroupLedger.LoadAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (ledger is null)
            return Result.Failure<ConsolidationDto>(Error.NotFound("Consolidation.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var usedCompanyIds = ledger.SinceInception.Where(l => l.CompanyId is not null).Select(l => l.CompanyId!.Value).ToHashSet();
        var companies = await dbContext.Companies.AsNoTracking()
            .Where(c => c.IsActive || usedCompanyIds.Contains(c.Id))
            .OrderBy(c => c.Code)
            .ToListAsync(cancellationToken);

        var columns = companies.Select(c => new ConsolidationColumnDto(c.Id, c.Code, c.Name)).ToList();

        // Documents that do not carry a company (invoices, payments...) post without one; they still belong to the group.
        if (ledger.SinceInception.Any(l => l.CompanyId is null))
            columns.Add(new ConsolidationColumnDto(null, "UNASSIGNED", "Not assigned to a company"));

        var accountIds = ledger.SinceInception.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        var lines = ledger.SinceInception
            .GroupBy(l => l.AccountId)
            .Select(g =>
            {
                var account = accounts[g.Key];
                var balances = columns.Select(c => g.Where(l => l.CompanyId == c.CompanyId).Sum(l => l.Net)).ToList();
                var eliminations = -g.Where(GroupLedger.IsIntercompany).Sum(l => l.Net);
                return new ConsolidationLineDto(account.Id, account.Code, account.Name, account.Type, balances, eliminations, balances.Sum() + eliminations);
            })
            .Where(l => l.Balances.Any(b => b != 0) || l.Eliminations != 0)
            .OrderBy(l => l.AccountCode)
            .ToList();

        var summaries = columns
            .Select(c => Summarize(c.Code, ledger, accounts, l => l.CompanyId == c.CompanyId, negate: false))
            .Append(Summarize("ELIMINATIONS", ledger, accounts, GroupLedger.IsIntercompany, negate: true))
            .ToList();

        var consolidated = new ConsolidationSummaryDto(
            "CONSOLIDATED",
            summaries.Sum(s => s.Revenue), summaries.Sum(s => s.Expenses), summaries.Sum(s => s.NetIncome),
            summaries.Sum(s => s.Assets), summaries.Sum(s => s.Liabilities), summaries.Sum(s => s.Equity));
        summaries.Add(consolidated);

        return Result.Success(new ConsolidationDto(
            ledger.FiscalYear.Id, ledger.FiscalYear.Name, ledger.Period.Id, ledger.Period.Name, columns, lines, summaries,
            lines.Sum(l => l.Eliminations)));
    }

    private static ConsolidationSummaryDto Summarize(
        string column, GroupLedger.Snapshot ledger, IReadOnlyDictionary<Guid, Account> accounts, Func<GroupLedger.Line, bool> include, bool negate)
    {
        var sign = negate ? -1m : 1m;

        decimal Net(IEnumerable<GroupLedger.Line> source, AccountType type) =>
            sign * source.Where(l => include(l) && accounts.TryGetValue(l.AccountId, out var a) && a.Type == type).Sum(l => l.Net);

        var revenue = -Net(ledger.YearToDate, AccountType.Revenue);
        var expenses = Net(ledger.YearToDate, AccountType.Expense);

        return new ConsolidationSummaryDto(
            column, revenue, expenses, revenue - expenses,
            Net(ledger.SinceInception, AccountType.Asset), -Net(ledger.SinceInception, AccountType.Liability), -Net(ledger.SinceInception, AccountType.Equity));
    }
}

// ---- Intercompany reconciliation -------------------------------------------------------------------

/// <summary>
/// Spec §49 Intercompany Reconciliation: for every pair of companies that trade, what each one's books say the other
/// owes (balance-sheet lines tagged with the partner, since inception) and the intercompany revenue/expense between them
/// for the fiscal year. Each pair's two sides must cancel; a difference means one company booked something the other did
/// not -- and would leave the consolidation's eliminations out of balance.
/// </summary>
public sealed record GetIntercompanyReconciliationQuery(Guid FiscalPeriodId) : IQuery<Result<IntercompanyReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:intercompany:read";
}

public sealed class GetIntercompanyReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetIntercompanyReconciliationQuery, Result<IntercompanyReconciliationDto>>
{
    public async Task<Result<IntercompanyReconciliationDto>> Handle(GetIntercompanyReconciliationQuery request, CancellationToken cancellationToken)
    {
        var ledger = await GroupLedger.LoadAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (ledger is null)
            return Result.Failure<IntercompanyReconciliationDto>(Error.NotFound("IntercompanyReconciliation.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountTypes = await dbContext.Accounts.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Type, cancellationToken);
        var companies = await dbContext.Companies.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        static bool IsBalanceSheet(AccountType type) => type is AccountType.Asset or AccountType.Liability or AccountType.Equity;

        decimal Side(IEnumerable<GroupLedger.Line> source, Guid company, Guid partner, bool balanceSheet) => source
            .Where(l => l.CompanyId == company && l.PartnerId == partner && IsBalanceSheet(accountTypes[l.AccountId]) == balanceSheet)
            .Sum(l => l.Net);

        var pairs = ledger.SinceInception.Where(GroupLedger.IsIntercompany)
            .Select(l => (A: l.CompanyId!.Value, B: l.PartnerId!.Value))
            .Select(p => string.CompareOrdinal(companies[p.A], companies[p.B]) <= 0 ? p : (A: p.B, B: p.A))
            .Distinct()
            .OrderBy(p => companies[p.A]).ThenBy(p => companies[p.B])
            .ToList();

        var lines = pairs.Select(p =>
        {
            var bsA = Side(ledger.SinceInception, p.A, p.B, balanceSheet: true);
            var bsB = Side(ledger.SinceInception, p.B, p.A, balanceSheet: true);
            var plA = Side(ledger.YearToDate, p.A, p.B, balanceSheet: false);
            var plB = Side(ledger.YearToDate, p.B, p.A, balanceSheet: false);
            return new IntercompanyReconciliationLineDto(p.A, companies[p.A], p.B, companies[p.B], bsA, bsB, bsA + bsB, plA, plB, plA + plB);
        }).ToList();

        return Result.Success(new IntercompanyReconciliationDto(
            ledger.Period.Id, ledger.Period.Name, lines, lines.Sum(l => Math.Abs(l.BalanceSheetDifference) + Math.Abs(l.ProfitAndLossDifference))));
    }
}
