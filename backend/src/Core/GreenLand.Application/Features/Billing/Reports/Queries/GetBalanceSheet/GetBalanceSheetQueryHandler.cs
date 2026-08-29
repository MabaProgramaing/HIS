using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetBalanceSheet;

public sealed class GetBalanceSheetQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetBalanceSheetQuery, Result<BalanceSheetDto>>
{
    public async Task<Result<BalanceSheetDto>> Handle(GetBalanceSheetQuery request, CancellationToken cancellationToken)
    {
        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (activity is null)
            return Result.Failure<BalanceSheetDto>(Error.NotFound("BalanceSheet.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = activity.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var assets = BuildSection(activity.Totals, accountsById, AccountType.Asset, creditNormal: false);
        var liabilities = BuildSection(activity.Totals, accountsById, AccountType.Liability, creditNormal: true);
        var equity = BuildSection(activity.Totals, accountsById, AccountType.Equity, creditNormal: true);

        // No stored Equity account carries the current (not-yet-closed) year's Revenue/Expense
        // activity -- that only happens for real once CloseFiscalYearCommand posts a real Closing
        // Journal Entry (spec §117). Until then (and for the still-open year a report is usually run
        // against), this computed line is what makes Assets = Liabilities + Equity hold: it is
        // exactly the same Net Income figure the Income Statement already reports for this period.
        // For an already-closed year this naturally reads zero, since the real closing entry already
        // zeroed Revenue/Expense and moved the amount into Retained Earnings itself -- no branching
        // on the fiscal year's own status needed.
        var totalRevenue = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Revenue).Sum(t => t.TotalCredit - t.TotalDebit);
        var totalExpenses = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Expense).Sum(t => t.TotalDebit - t.TotalCredit);
        var currentYearEarnings = totalRevenue - totalExpenses;

        if (currentYearEarnings != 0)
            equity = [.. equity, new BalanceSheetLineDto(Guid.Empty, string.Empty, "Current Year Earnings", currentYearEarnings)];

        var dto = new BalanceSheetDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            assets, assets.Sum(l => l.Balance),
            liabilities, liabilities.Sum(l => l.Balance),
            equity, equity.Sum(l => l.Balance));

        return Result.Success(dto);
    }

    /// <summary>Shows each account's balance on its own natural side: a debit-normal account
    /// (Assets) as debit-minus-credit, a credit-normal one (Liabilities/Equity) as
    /// credit-minus-debit -- so a healthy account of that type reads as a positive number, the
    /// convention a real Balance Sheet uses rather than a raw signed figure.</summary>
    private static List<BalanceSheetLineDto> BuildSection(
        IReadOnlyList<PeriodToDateActivity.AccountTotals> totals, IReadOnlyDictionary<Guid, Account> accountsById, AccountType type, bool creditNormal)
    {
        return totals
            .Where(t => accountsById[t.AccountId].Type == type)
            .Select(t =>
            {
                var account = accountsById[t.AccountId];
                var balance = creditNormal ? t.TotalCredit - t.TotalDebit : t.TotalDebit - t.TotalCredit;
                return new BalanceSheetLineDto(account.Id, account.Code, account.Name, balance);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();
    }
}
