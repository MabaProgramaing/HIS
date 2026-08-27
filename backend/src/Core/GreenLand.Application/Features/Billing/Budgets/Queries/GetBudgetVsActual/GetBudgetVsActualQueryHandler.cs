using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;
using GreenLand.Application.Features.Billing.Reports;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.GetBudgetVsActual;

public sealed class GetBudgetVsActualQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetBudgetVsActualQuery, Result<IReadOnlyList<BudgetVsActualLineDto>>>
{
    public async Task<Result<IReadOnlyList<BudgetVsActualLineDto>>> Handle(GetBudgetVsActualQuery request, CancellationToken cancellationToken)
    {
        var budget = await dbContext.Budgets.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken);

        if (budget is null)
            return Result.Failure<IReadOnlyList<BudgetVsActualLineDto>>(Error.NotFound("BudgetVsActual.BudgetNotFound", $"Budget '{request.BudgetId}' was not found."));

        var resolution = await PeriodToDateActivity.ResolvePeriodAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (resolution is null)
            return Result.Failure<IReadOnlyList<BudgetVsActualLineDto>>(Error.Validation("BudgetVsActual.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        if (resolution.FiscalYear.Id != budget.FiscalYearId)
            return Result.Failure<IReadOnlyList<BudgetVsActualLineDto>>(Error.Validation(
                "BudgetVsActual.WrongFiscalYear", "The fiscal period must belong to this budget's own fiscal year."));

        var periodIdsInYearToDate = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == budget.FiscalYearId && p.EndDate <= resolution.Period.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var budgetLines = await dbContext.BudgetLines.AsNoTracking()
            .Where(l => l.BudgetId == request.BudgetId && periodIdsInYearToDate.Contains(l.FiscalPeriodId))
            .ToListAsync(cancellationToken);

        var budgetedByKey = budgetLines
            .GroupBy(l => (l.AccountId, l.CostCenterId))
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BudgetedAmount));

        var actualLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => resolution.PostedEntryIds.Contains(l.JournalEntryId))
            .Select(l => new { l.AccountId, l.CostCenterId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
            .ToListAsync(cancellationToken);

        var actualByKey = actualLines
            .GroupBy(l => (l.AccountId, l.CostCenterId))
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var accountIds = budgetedByKey.Keys.Select(k => k.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);

        var costCenterIds = budgetedByKey.Keys.Where(k => k.CostCenterId is not null).Select(k => k.CostCenterId!.Value).Distinct().ToList();
        var costCentersById = await dbContext.BillingCostCenters.AsNoTracking()
            .Where(c => costCenterIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var result = budgetedByKey
            .Select(kvp =>
            {
                var (accountId, costCenterId) = kvp.Key;
                var account = accountsById[accountId];
                var budgetedAmount = kvp.Value;

                var actual = actualByKey.GetValueOrDefault((accountId, costCenterId));
                var actualAmount = account.NormalBalance == NormalBalance.Debit
                    ? actual.Debit - actual.Credit
                    : actual.Credit - actual.Debit;

                var varianceAmount = budgetedAmount - actualAmount;
                var variancePercentage = budgetedAmount == 0 ? (decimal?)null : Math.Round(varianceAmount / budgetedAmount * 100, 2);

                return new BudgetVsActualLineDto(
                    accountId, account.Code, account.Name,
                    costCenterId, costCenterId is { } id ? costCentersById[id] : null,
                    budgetedAmount, actualAmount, varianceAmount, variancePercentage);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        return Result.Success<IReadOnlyList<BudgetVsActualLineDto>>(result);
    }
}
