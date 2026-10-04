using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Application.Features.Inventory.Analytics;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Dashboard;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>The headline figures (spec §74). A null is a figure the viewer may not see (spec §61), not a zero.</summary>
public sealed record DashboardKpisDto(
    decimal Revenue,
    decimal Expenses,
    decimal? CostOfSales,
    decimal? GrossProfit,
    decimal? NetProfit,
    decimal Receivables,
    decimal Payables,
    decimal? Cash);

/// <param name="Month">First day of the month.</param>
public sealed record DashboardTrendPointDto(DateOnly Month, decimal Revenue, decimal Expenses, decimal? GrossProfit, decimal? NetProfit, decimal? NetCashFlow);

public sealed record DashboardPartyDto(Guid Id, string Code, string Name, decimal Amount);

/// <summary>One dimension's share of year-to-date revenue (spec §74 branch/department cuts). Null id/code/name
/// is the share posted with no branch/department at all.</summary>
public sealed record DashboardDimensionCutDto(Guid? Id, string? Code, string? Name, decimal Revenue);

public sealed record DashboardBudgetDto(Guid BudgetId, string Code, string Name, BudgetVersion Version, decimal Budgeted, decimal Actual, decimal Variance);

/// <summary>Spec §201-202. Ratios are null when their denominator is zero or the viewer may not see an input.</summary>
public sealed record DashboardHealthDto(
    decimal? CurrentRatio,
    decimal? QuickRatio,
    decimal? GrossMarginPercent,
    decimal? NetMarginPercent,
    decimal? DaysSalesOutstanding,
    decimal? DaysPayableOutstanding,
    decimal? WorkingCapital,
    decimal? OverdueReceivablePercent,
    decimal? OverduePayablePercent);

/// <summary>What the viewer is allowed to see, so the page can say "restricted" rather than show a blank.</summary>
public sealed record DashboardVisibilityDto(bool Cost, bool Margin, bool NetProfit, bool BankBalance);

public sealed record FinancialDashboardDto(
    DateOnly From,
    DateOnly To,
    DashboardVisibilityDto Visibility,
    DashboardKpisDto Kpis,
    IReadOnlyList<DashboardTrendPointDto> Trend,
    IReadOnlyList<DashboardPartyDto> TopCustomers,
    IReadOnlyList<DashboardPartyDto> TopSuppliers,
    AgingBucketsDto ArAging,
    AgingBucketsDto ApAging,
    DashboardBudgetDto? Budget,
    DashboardHealthDto Health,
    IReadOnlyList<DashboardPartyDto> TopProducts,
    IReadOnlyList<DashboardDimensionCutDto> RevenueByBranch,
    IReadOnlyList<DashboardDimensionCutDto> RevenueByDepartment,
    // Null when the caller lacks inventory:analytics:read -- Inventory's own KPI report is a separate
    // module's permission, not a billing one (spec §203).
    IReadOnlyList<InventoryKpiDto>? InventoryKpis);

// ---- Query -------------------------------------------------------------------------------------

/// <summary>
/// The CEO/CFO dashboard (spec §74, §201-202): year to date as of <paramref name="AsOf"/> (from the start of
/// the fiscal year containing it, or 1 January when none is set up), with twelve months of trend.
/// </summary>
public sealed record GetFinancialDashboardQuery(DateOnly? AsOf = null) : IQuery<Result<FinancialDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "billing:dashboard:read";
}

/// <summary>
/// Read-only aggregates over the posted general ledger and the open invoice subledgers (spec §151-152) -- no
/// read model of its own, so it can never disagree with the statements it drills down to.
///
/// <para>Definitions, since the chart of accounts carries only the five root types: Revenue and Expenses are
/// the Revenue/Expense accounts' movement. Cost of Sales is the movement on the accounts Inventory's posting map
/// uses for consumed/issued stock (where delivered goods are costed). Cash is the balance of cash accounts.
/// Current assets are cash + receivables + inventory on hand; current liabilities are payables + goods received
/// not invoiced -- the chart has no current/non-current split, so this is the working-capital core, not every
/// short-term balance.</para>
/// </summary>
public sealed class GetFinancialDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, ICurrentUserService currentUser)
    : IRequestHandler<GetFinancialDashboardQuery, Result<FinancialDashboardDto>>
{
    private const int TopCount = 5;
    private const int TrendMonths = 12;

    public async Task<Result<FinancialDashboardDto>> Handle(GetFinancialDashboardQuery request, CancellationToken cancellationToken)
    {
        var to = request.AsOf ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var fiscalYearStart = await dbContext.FiscalYears.AsNoTracking()
            .Where(y => y.StartDate <= to && y.EndDate >= to)
            .Select(y => (DateOnly?)y.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        var from = fiscalYearStart ?? new DateOnly(to.Year, 1, 1);
        var trendStart = new DateOnly(to.Year, to.Month, 1).AddMonths(1 - TrendMonths);
        var windowStart = from < trendStart ? from : trendStart;

        var visibility = new DashboardVisibilityDto(
            currentUser.HasPermission(SensitiveFinancialPermissions.ViewCost),
            currentUser.HasPermission(SensitiveFinancialPermissions.ViewMargin),
            currentUser.HasPermission(SensitiveFinancialPermissions.ViewNetProfit),
            currentUser.HasPermission(SensitiveFinancialPermissions.ViewBankBalance));

        var accounts = await dbContext.Accounts.AsNoTracking()
            .Select(a => new { a.Id, a.Type, a.IsCashAccount })
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var maps = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
            .Where(m => m.IsActive)
            .Select(m => new { m.Purpose, m.AccountId })
            .ToListAsync(cancellationToken);

        var cogsAccounts = maps.Where(m => m.Purpose is InventoryPostingPurpose.ConsumptionExpense or InventoryPostingPurpose.CostOfGoodsSold).Select(m => m.AccountId).ToHashSet();
        var inventoryAccounts = maps.Where(m => m.Purpose == InventoryPostingPurpose.InventoryAsset).Select(m => m.AccountId).ToHashSet();
        var grniAccounts = maps.Where(m => m.Purpose == InventoryPostingPurpose.GoodsReceivedNotInvoiced).Select(m => m.AccountId).ToHashSet();
        var balanceAccounts = accounts.Values.Where(a => a.IsCashAccount).Select(a => a.Id)
            .Concat(inventoryAccounts).Concat(grniAccounts).Distinct().ToList();

        // Balances need every posting to date; movements only the window. One pass covers both.
        var lines = await (
                from l in dbContext.JournalEntryLines.AsNoTracking()
                join e in dbContext.JournalEntries.AsNoTracking() on l.JournalEntryId equals e.Id
                where (e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
                    && e.EntryDate <= to
                    && (e.EntryDate >= windowStart || balanceAccounts.Contains(l.AccountId))
                select new { e.EntryDate, l.AccountId, Debit = l.BaseCurrencyDebitAmount, Credit = l.BaseCurrencyCreditAmount, l.BranchId, l.DepartmentId })
            .ToListAsync(cancellationToken);

        var ledger = lines.Select(l => new Movement(l.EntryDate, l.AccountId, l.Debit, l.Credit,
            accounts.TryGetValue(l.AccountId, out var a) ? a.Type : (AccountType?)null, l.BranchId, l.DepartmentId)).ToList();

        var ytd = ledger.Where(m => m.Date >= from).ToList();
        var revenue = ytd.Where(m => m.Type == AccountType.Revenue).Sum(m => m.Credit - m.Debit);
        var expenses = ytd.Where(m => m.Type == AccountType.Expense).Sum(m => m.Debit - m.Credit);
        var costOfSales = ytd.Where(m => cogsAccounts.Contains(m.AccountId)).Sum(m => m.Debit - m.Credit);
        var grossProfit = revenue - costOfSales;
        var netProfit = revenue - expenses;

        var revenueLines = ytd.Where(m => m.Type == AccountType.Revenue).ToList();
        var revenueByBranch = await DimensionCutAsync(
            revenueLines, m => m.BranchId, dbContext.Branches.AsNoTracking(), b => b.Id, b => b.Code, b => b.Name, cancellationToken);
        var revenueByDepartment = await DimensionCutAsync(
            revenueLines, m => m.DepartmentId, dbContext.Departments.AsNoTracking(), d => d.Id, d => d.Code, d => d.Name, cancellationToken);

        var cash = ledger.Where(m => accounts.TryGetValue(m.AccountId, out var a) && a.IsCashAccount).Sum(m => m.Debit - m.Credit);
        var inventory = ledger.Where(m => inventoryAccounts.Contains(m.AccountId)).Sum(m => m.Debit - m.Credit);
        var grni = ledger.Where(m => grniAccounts.Contains(m.AccountId)).Sum(m => m.Credit - m.Debit);

        var arAging = await new GetArAgingReportQueryHandler(dbContext, clock).Handle(new GetArAgingReportQuery(to), cancellationToken);
        var apAging = await new GetApAgingReportQueryHandler(dbContext, clock).Handle(new GetApAgingReportQuery(to), cancellationToken);

        if (arAging.IsFailure)
            return Result.Failure<FinancialDashboardDto>(arAging.FirstError);

        if (apAging.IsFailure)
            return Result.Failure<FinancialDashboardDto>(apAging.FirstError);

        var ar = arAging.Value.Totals;
        var ap = apAging.Value.Totals;

        var trend = Enumerable.Range(0, TrendMonths).Select(i =>
        {
            var month = trendStart.AddMonths(i);
            var inMonth = ledger.Where(m => m.Date >= month && m.Date < month.AddMonths(1)).ToList();
            var monthRevenue = inMonth.Where(m => m.Type == AccountType.Revenue).Sum(m => m.Credit - m.Debit);
            var monthExpenses = inMonth.Where(m => m.Type == AccountType.Expense).Sum(m => m.Debit - m.Credit);
            var monthCogs = inMonth.Where(m => cogsAccounts.Contains(m.AccountId)).Sum(m => m.Debit - m.Credit);
            var monthCash = inMonth.Where(m => accounts.TryGetValue(m.AccountId, out var a) && a.IsCashAccount).Sum(m => m.Debit - m.Credit);

            return new DashboardTrendPointDto(
                month, monthRevenue, monthExpenses,
                visibility.Margin ? monthRevenue - monthCogs : null,
                visibility.NetProfit ? monthRevenue - monthExpenses : null,
                visibility.BankBalance ? monthCash : null);
        }).ToList();

        var days = to.DayNumber - from.DayNumber + 1;
        var currentAssets = cash + ar.Total + inventory;
        var currentLiabilities = ap.Total + grni;

        var health = new DashboardHealthDto(
            CurrentRatio: visibility.BankBalance ? Ratio(currentAssets, currentLiabilities) : null,
            QuickRatio: visibility.BankBalance ? Ratio(cash + ar.Total, currentLiabilities) : null,
            GrossMarginPercent: visibility.Margin ? Percent(grossProfit, revenue) : null,
            NetMarginPercent: visibility.NetProfit ? Percent(netProfit, revenue) : null,
            DaysSalesOutstanding: revenue > 0 ? Math.Round(ar.Total / revenue * days, 1) : null,
            DaysPayableOutstanding: visibility.Cost && costOfSales > 0 ? Math.Round(ap.Total / costOfSales * days, 1) : null,
            WorkingCapital: visibility.BankBalance ? currentAssets - currentLiabilities : null,
            OverdueReceivablePercent: Percent(ar.Total - ar.Current, ar.Total),
            OverduePayablePercent: Percent(ap.Total - ap.Current, ap.Total));

        var kpis = new DashboardKpisDto(
            revenue, expenses,
            visibility.Cost ? costOfSales : null,
            visibility.Margin ? grossProfit : null,
            visibility.NetProfit ? netProfit : null,
            ar.Total, ap.Total,
            visibility.BankBalance ? cash : null);

        // Composed the same way ReconciliationCenter composes its own cross-subledger sections: calling
        // Handle() directly skips the outer pipeline (including FacilityScopeBehavior), so this reads every
        // facility's stock regardless of the caller's own facility -- accepted here the same way, since only
        // a caller already holding inventory:analytics:read sees this section at all.
        IReadOnlyList<InventoryKpiDto>? inventoryKpis = null;

        if (currentUser.HasPermission("inventory:analytics:read"))
        {
            var inventoryReport = await new GetInventoryKpisQueryHandler(dbContext).Handle(new GetInventoryKpisQuery(from, to), cancellationToken);

            if (inventoryReport.IsSuccess)
                inventoryKpis = inventoryReport.Value.Kpis;
        }

        return Result.Success(new FinancialDashboardDto(
            from, to, visibility, kpis, trend,
            await TopCustomersAsync(from, to, cancellationToken),
            await TopSuppliersAsync(from, to, cancellationToken),
            ar, ap,
            await BudgetAsync(to, from, ledger, cancellationToken),
            health,
            await TopProductsAsync(from, to, cancellationToken),
            revenueByBranch,
            revenueByDepartment,
            inventoryKpis));
    }

    private sealed record Movement(DateOnly Date, Guid AccountId, decimal Debit, decimal Credit, AccountType? Type, Guid? BranchId, Guid? DepartmentId);

    private async Task<IReadOnlyList<DashboardPartyDto>> TopCustomersAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to
                && (i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid || i.Status == SalesInvoiceStatus.Paid))
            .Select(i => new { i.CustomerId, Amount = i.BaseAmount })
            .ToListAsync(cancellationToken);

        var top = invoices.GroupBy(i => i.CustomerId)
            .Select(g => (Id: g.Key, Amount: g.Sum(i => i.Amount)))
            .OrderByDescending(x => x.Amount).Take(TopCount).ToList();

        var ids = top.Select(t => t.Id).ToList();
        var names = await dbContext.Customers.AsNoTracking().Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => new { c.Code, c.Name }, cancellationToken);

        return top.Select(t => new DashboardPartyDto(t.Id, names[t.Id].Code, names[t.Id].Name, t.Amount)).ToList();
    }

    private async Task<IReadOnlyList<DashboardPartyDto>> TopSuppliersAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var invoices = await dbContext.PurchaseInvoices.AsNoTracking()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to
                && (i.Status == PurchaseInvoiceStatus.Posted || i.Status == PurchaseInvoiceStatus.PartiallyPaid || i.Status == PurchaseInvoiceStatus.Paid))
            .Select(i => new { i.SupplierId, Amount = i.BaseAmount })
            .ToListAsync(cancellationToken);

        var top = invoices.GroupBy(i => i.SupplierId)
            .Select(g => (Id: g.Key, Amount: g.Sum(i => i.Amount)))
            .OrderByDescending(x => x.Amount).Take(TopCount).ToList();

        var ids = top.Select(t => t.Id).ToList();
        var names = await dbContext.BillingSuppliers.AsNoTracking().Where(s => ids.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => new { s.Code, s.Name }, cancellationToken);

        return top.Select(t => new DashboardPartyDto(t.Id, names[t.Id].Code, names[t.Id].Name, t.Amount)).ToList();
    }

    private async Task<IReadOnlyList<DashboardPartyDto>> TopProductsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var lines = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.InvoiceDate >= from && i.InvoiceDate <= to
                && (i.Status == SalesInvoiceStatus.Posted || i.Status == SalesInvoiceStatus.PartiallyPaid || i.Status == SalesInvoiceStatus.Paid))
            .SelectMany(i => i.Lines)
            .Where(l => l.ItemId != null)
            .Select(l => new { ItemId = l.ItemId!.Value, l.NetAmount })
            .ToListAsync(cancellationToken);

        var top = lines.GroupBy(l => l.ItemId)
            .Select(g => (Id: g.Key, Amount: g.Sum(l => l.NetAmount)))
            .OrderByDescending(x => x.Amount).Take(TopCount).ToList();

        var ids = top.Select(t => t.Id).ToList();
        var names = await dbContext.Items.AsNoTracking().Where(i => ids.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => new { i.Code, i.Name }, cancellationToken);

        return top.Where(t => names.ContainsKey(t.Id)).Select(t => new DashboardPartyDto(t.Id, names[t.Id].Code, names[t.Id].Name, t.Amount)).ToList();
    }

    /// <summary>Every dimension value revenue was posted with, and its year-to-date share -- spec §74's
    /// "revenue by branch/department" cuts. Grouped and named in memory: the reference table (branches,
    /// departments) is small master data, and the group key is a plain in-memory field on <see cref="Movement"/>,
    /// not something the two different dimension tables could be joined to in one shared SQL query.</summary>
    private static async Task<IReadOnlyList<DashboardDimensionCutDto>> DimensionCutAsync<T>(
        IEnumerable<Movement> revenueLines, Func<Movement, Guid?> key, IQueryable<T> table,
        Func<T, Guid> id, Func<T, string> code, Func<T, string> name, CancellationToken cancellationToken)
    {
        var grouped = revenueLines.GroupBy(key).Select(g => (Id: g.Key, Revenue: g.Sum(m => m.Credit - m.Debit))).ToList();
        var reference = await table.ToListAsync(cancellationToken);
        var byId = reference.ToDictionary(id);

        return grouped
            .Select(g => new DashboardDimensionCutDto(
                g.Id,
                g.Id is { } gid && byId.TryGetValue(gid, out var row) ? code(row) : null,
                g.Id is { } gid2 && byId.TryGetValue(gid2, out var row2) ? name(row2) : null,
                g.Revenue))
            .OrderByDescending(x => x.Revenue)
            .ToList();
    }

    /// <summary>The most recently created budget of the fiscal year: its lines for periods ended by
    /// <paramref name="to"/> against the same accounts' year-to-date movement, each signed by its normal balance.</summary>
    private async Task<DashboardBudgetDto?> BudgetAsync(DateOnly to, DateOnly from, IReadOnlyList<Movement> ledger, CancellationToken cancellationToken)
    {
        var fiscalYearId = await dbContext.FiscalYears.AsNoTracking()
            .Where(y => y.StartDate <= to && y.EndDate >= to)
            .Select(y => (Guid?)y.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (fiscalYearId is null)
            return null;

        // Few budgets per year; ordered in memory because not every provider can sort a DateTimeOffset.
        var budget = (await dbContext.Budgets.AsNoTracking()
                .Where(b => b.FiscalYearId == fiscalYearId)
                .ToListAsync(cancellationToken))
            .MaxBy(b => b.CreatedAt);

        if (budget is null)
            return null;

        var periodIds = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == fiscalYearId && p.EndDate <= to)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var lines = await dbContext.BudgetLines.AsNoTracking()
            .Where(l => l.BudgetId == budget.Id && periodIds.Contains(l.FiscalPeriodId))
            .Select(l => new { l.AccountId, l.BudgetedAmount })
            .ToListAsync(cancellationToken);

        var accountIds = lines.Select(l => l.AccountId).ToHashSet();
        var types = await dbContext.Accounts.AsNoTracking().Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.NormalBalance, cancellationToken);

        var actual = ledger.Where(m => m.Date >= from && accountIds.Contains(m.AccountId))
            .Sum(m => types[m.AccountId] == NormalBalance.Debit ? m.Debit - m.Credit : m.Credit - m.Debit);
        var budgeted = lines.Sum(l => l.BudgetedAmount);

        return new DashboardBudgetDto(budget.Id, budget.Code, budget.Name, budget.Version, budgeted, actual, budgeted - actual);
    }

    private static decimal? Ratio(decimal numerator, decimal denominator) =>
        denominator == 0 ? null : Math.Round(numerator / denominator, 2);

    private static decimal? Percent(decimal numerator, decimal denominator) =>
        denominator == 0 ? null : Math.Round(numerator / denominator * 100m, 1);
}
