using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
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
        // Asset/Liability/Equity are permanent accounts -- their balance carries forward regardless
        // of the fiscal-year boundary, so they need the since-inception figure (the same reasoning
        // behind Cash Flow Statement's own BeginningCash fix), not ComputeAsync's fiscal-year-scoped
        // one, which would otherwise silently reset every account to zero at each fiscal year's start.
        var sinceInception = await PeriodToDateActivity.ComputeSinceInceptionAsync(dbContext, request.FiscalPeriodId, cancellationToken, request.CompanyId);

        if (sinceInception is null)
            return Result.Failure<BalanceSheetDto>(Error.NotFound("BalanceSheet.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = sinceInception.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var assets = BuildSection(sinceInception.Totals, accountsById, AccountType.Asset, creditNormal: false);
        var liabilities = BuildSection(sinceInception.Totals, accountsById, AccountType.Liability, creditNormal: true);
        var equity = BuildSection(sinceInception.Totals, accountsById, AccountType.Equity, creditNormal: true);

        // Revenue/Expense reset every fiscal year in principle, but only for real once
        // CloseFiscalYearCommand actually posts its Closing Journal Entry (spec §117) -- so what
        // belongs here is every Revenue/Expense account's own since-inception balance too (not just
        // the selected fiscal year's own activity): a still-Open year's own not-yet-closed income sits
        // in these accounts exactly like any other unclosed balance, and a real closing entry zeroes
        // them the moment it posts. Using the same sinceInception.Totals as the permanent accounts
        // above, rather than a fiscal-year-scoped figure, means this line correctly reads zero once
        // every fiscal year up through the selected period has been closed, and correctly still shows
        // an earlier, still-Open year's own leftover income even when viewed from a later fiscal
        // year's own report -- with no branching on any fiscal year's status needed anywhere.
        var totalRevenue = sinceInception.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Revenue).Sum(t => t.TotalCredit - t.TotalDebit);
        var totalExpenses = sinceInception.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Expense).Sum(t => t.TotalDebit - t.TotalCredit);
        var currentYearEarnings = totalRevenue - totalExpenses;

        if (currentYearEarnings != 0)
            equity = [.. equity, new BalanceSheetLineDto(Guid.Empty, string.Empty, "Current Year Earnings", currentYearEarnings)];

        var totalAssets = assets.Sum(l => l.Balance);
        var totalLiabilities = liabilities.Sum(l => l.Balance);
        var totalEquity = equity.Sum(l => l.Balance);

        var reportingCurrency = await DocumentCurrencies.ResolveReportingCurrencyCodeAsync(
            dbContext, request.ReportingCurrencyCode, request.CompanyId, cancellationToken);

        decimal? assetsReporting = null, liabilitiesReporting = null, equityReporting = null;

        if (reportingCurrency is not null)
        {
            var translated = await DocumentCurrencies.TranslateManyFromBaseAsync(dbContext, reportingCurrency, sinceInception.Period.EndDate, cancellationToken,
                totalAssets, totalLiabilities, totalEquity);

            if (translated.IsFailure)
                return Result.Failure<BalanceSheetDto>(translated.FirstError);

            (assetsReporting, liabilitiesReporting, equityReporting) = (translated.Value[0], translated.Value[1], translated.Value[2]);
        }

        var dto = new BalanceSheetDto(
            sinceInception.FiscalYear.Id, sinceInception.FiscalYear.Name, sinceInception.Period.Id, sinceInception.Period.Name,
            assets, totalAssets,
            liabilities, totalLiabilities,
            equity, totalEquity,
            reportingCurrency, assetsReporting, liabilitiesReporting, equityReporting);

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
