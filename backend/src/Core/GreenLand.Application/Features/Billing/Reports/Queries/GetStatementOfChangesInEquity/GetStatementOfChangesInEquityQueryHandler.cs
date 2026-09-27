using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetStatementOfChangesInEquity;

public sealed class GetStatementOfChangesInEquityQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStatementOfChangesInEquityQuery, Result<StatementOfChangesInEquityDto>>
{
    public async Task<Result<StatementOfChangesInEquityDto>> Handle(GetStatementOfChangesInEquityQuery request, CancellationToken cancellationToken)
    {
        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, request.FiscalPeriodId, cancellationToken, request.CompanyId);

        if (activity is null)
            return Result.Failure<StatementOfChangesInEquityDto>(
                Error.NotFound("StatementOfChangesInEquity.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        // Real per-Equity-account beginning balances: everything posted in any fiscal period that
        // ended before this fiscal year started (spec §5 Opening Balances needs no separate stored
        // mechanism since this is derived live, the same reasoning behind Cash Flow Statement's own
        // BeginningCash fix). PeriodActivity itself stays scoped to just the selected fiscal year --
        // that is the entire point of a "changes in equity for the year" statement -- so an account
        // untouched this year but with real prior-year history still gets its correct BeginningBalance
        // (and EndingBalance) even though it contributes no PeriodActivity row-level activity here.
        var priorTotals = await PeriodToDateActivity.ComputeTotalsBeforeDateAsync(dbContext, activity.FiscalYear.StartDate, cancellationToken, request.CompanyId);
        var priorTotalsByAccount = priorTotals.ToDictionary(t => t.AccountId);

        var accountIds = activity.Totals.Select(t => t.AccountId).Union(priorTotals.Select(t => t.AccountId)).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var equityAccounts = accountIds
            .Where(id => accountsById[id].Type == AccountType.Equity)
            .Select(id =>
            {
                var account = accountsById[id];
                var priorTotal = priorTotalsByAccount.GetValueOrDefault(id);
                var beginningBalance = (priorTotal?.TotalCredit ?? 0m) - (priorTotal?.TotalDebit ?? 0m); // Equity is credit-normal
                var currentTotal = activity.Totals.FirstOrDefault(t => t.AccountId == id);
                var periodActivity = (currentTotal?.TotalCredit ?? 0m) - (currentTotal?.TotalDebit ?? 0m);
                return new EquityAccountChangeDto(account.Id, account.Code, account.Name, beginningBalance, periodActivity, beginningBalance + periodActivity);
            })
            .OrderBy(a => a.AccountCode)
            .ToList();

        var totalRevenue = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Revenue).Sum(t => t.TotalCredit - t.TotalDebit);
        var totalExpenses = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Expense).Sum(t => t.TotalDebit - t.TotalCredit);
        var netIncomeForPeriod = totalRevenue - totalExpenses;

        var totalEndingEquity = equityAccounts.Sum(a => a.EndingBalance);

        var impliedEndingEquity = totalEndingEquity + netIncomeForPeriod;

        var reportingCurrency = await DocumentCurrencies.ResolveReportingCurrencyCodeAsync(
            dbContext, request.ReportingCurrencyCode, request.CompanyId, cancellationToken);

        decimal? endingReporting = null, impliedReporting = null;

        if (reportingCurrency is not null)
        {
            var translated = await DocumentCurrencies.TranslateManyFromBaseAsync(dbContext, reportingCurrency, activity.Period.EndDate, cancellationToken,
                totalEndingEquity, impliedEndingEquity);

            if (translated.IsFailure)
                return Result.Failure<StatementOfChangesInEquityDto>(translated.FirstError);

            (endingReporting, impliedReporting) = (translated.Value[0], translated.Value[1]);
        }

        var dto = new StatementOfChangesInEquityDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            equityAccounts,
            equityAccounts.Sum(a => a.BeginningBalance),
            equityAccounts.Sum(a => a.PeriodActivity),
            totalEndingEquity,
            netIncomeForPeriod,
            impliedEndingEquity,
            reportingCurrency, endingReporting, impliedReporting);

        return Result.Success(dto);
    }
}
