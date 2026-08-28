using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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
        var activity = await PeriodToDateActivity.ComputeAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (activity is null)
            return Result.Failure<StatementOfChangesInEquityDto>(
                Error.NotFound("StatementOfChangesInEquity.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var accountIds = activity.Totals.Select(t => t.AccountId).ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        // No Opening Balances (spec §5) or period-end closing (§116-119) exist yet, so every
        // Equity account's beginning balance is always zero -- the same documented limitation as
        // the Balance Sheet's own Equity section.
        const decimal beginningBalance = 0m;

        var equityAccounts = activity.Totals
            .Where(t => accountsById[t.AccountId].Type == AccountType.Equity)
            .Select(t =>
            {
                var account = accountsById[t.AccountId];
                var periodActivity = t.TotalCredit - t.TotalDebit; // Equity is credit-normal
                return new EquityAccountChangeDto(account.Id, account.Code, account.Name, beginningBalance, periodActivity, beginningBalance + periodActivity);
            })
            .OrderBy(a => a.AccountCode)
            .ToList();

        var totalRevenue = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Revenue).Sum(t => t.TotalCredit - t.TotalDebit);
        var totalExpenses = activity.Totals.Where(t => accountsById[t.AccountId].Type == AccountType.Expense).Sum(t => t.TotalDebit - t.TotalCredit);
        var netIncomeForPeriod = totalRevenue - totalExpenses;

        var totalEndingEquity = equityAccounts.Sum(a => a.EndingBalance);

        var dto = new StatementOfChangesInEquityDto(
            activity.FiscalYear.Id, activity.FiscalYear.Name, activity.Period.Id, activity.Period.Name,
            equityAccounts,
            equityAccounts.Sum(a => a.BeginningBalance),
            equityAccounts.Sum(a => a.PeriodActivity),
            totalEndingEquity,
            netIncomeForPeriod,
            totalEndingEquity + netIncomeForPeriod);

        return Result.Success(dto);
    }
}
