using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;

public sealed class GetTrialBalanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTrialBalanceQuery, Result<TrialBalanceDto>>
{
    public async Task<Result<TrialBalanceDto>> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        // A Trial Balance's whole purpose is proving total debits equal total credits, which requires
        // every account -- Asset/Liability/Equity and Revenue/Expense alike -- to be summed over the
        // exact same set of posted entries; a per-account-type scope (as Balance Sheet needs) would
        // silently drop one side of an out-of-range entry's own lines and falsely appear unbalanced.
        // Since-inception is what makes each account's own reported balance real too, the same
        // reasoning as Balance Sheet's own fix, just applied uniformly here instead of only to the
        // permanent accounts.
        var activity = await PeriodToDateActivity.ComputeSinceInceptionAsync(dbContext, request.FiscalPeriodId, cancellationToken, request.CompanyId);

        if (activity is null)
            return Result.Failure<TrialBalanceDto>(Error.NotFound("TrialBalance.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = activity.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var accountLines = activity.Totals
            .Select(t =>
            {
                var account = accountsById[t.AccountId];
                return new TrialBalanceLineDto(
                    account.Id, account.Code, account.Name, account.Type.ToString(), account.NormalBalance.ToString(),
                    t.TotalDebit, t.TotalCredit, t.TotalDebit - t.TotalCredit);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var totalDebit = accountLines.Sum(l => l.TotalDebit);
        var totalCredit = accountLines.Sum(l => l.TotalCredit);

        var reportingCurrency = await DocumentCurrencies.ResolveReportingCurrencyCodeAsync(
            dbContext, request.ReportingCurrencyCode, request.CompanyId, cancellationToken);

        decimal? debitReporting = null, creditReporting = null;

        if (reportingCurrency is not null)
        {
            var debit = await DocumentCurrencies.TranslateFromBaseAsync(dbContext, totalDebit, reportingCurrency, activity.Period.EndDate, cancellationToken);
            var credit = await DocumentCurrencies.TranslateFromBaseAsync(dbContext, totalCredit, reportingCurrency, activity.Period.EndDate, cancellationToken);

            if (debit.IsFailure)
                return Result.Failure<TrialBalanceDto>(debit.FirstError);

            if (credit.IsFailure)
                return Result.Failure<TrialBalanceDto>(credit.FirstError);

            (debitReporting, creditReporting) = (debit.Value, credit.Value);
        }

        var dto = new TrialBalanceDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            accountLines, totalDebit, totalCredit, reportingCurrency, debitReporting, creditReporting);

        return Result.Success(dto);
    }
}
