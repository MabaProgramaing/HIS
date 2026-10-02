using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets;
using GreenLand.Application.Features.Billing.Reports;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// The Budget Control rule (spec §54) as a function of a Journal Entry, so it can be applied both by
/// <see cref="BudgetControlBehavior{TRequest, TResponse}"/> to an entry someone posts by hand and by a document
/// posting (a purchase invoice) that builds its own entry and would otherwise never be seen by the pipeline.
/// The entry need not be saved: only its lines are read, and posted activity is read from the database.
/// </summary>
public static class BudgetControlCheck
{
    public static async Task<Error?> FindFirstViolationAsync(
        IApplicationDbContext dbContext, JournalEntry journalEntry, CancellationToken cancellationToken)
    {
        var resolution = await PeriodToDateActivity.ResolvePeriodAsync(dbContext, journalEntry.FiscalPeriodId, cancellationToken);

        if (resolution is null)
            return null;

        var periodIdsInYearToDate = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == resolution.FiscalYear.Id && p.EndDate <= resolution.Period.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var touchedAccountIds = journalEntry.Lines.Select(l => l.AccountId).Distinct().ToList();

        // Only budgets that count: a revision replaces what it revises, and a forecast never controls.
        var controllingBudgetIds = BudgetVersioning.ControllingIds(await dbContext.Budgets.AsNoTracking().ToListAsync(cancellationToken));

        var budgetedByKey = (await dbContext.BudgetLines.AsNoTracking()
                .Where(l => controllingBudgetIds.Contains(l.BudgetId) && touchedAccountIds.Contains(l.AccountId) && periodIdsInYearToDate.Contains(l.FiscalPeriodId))
                .ToListAsync(cancellationToken))
            .GroupBy(l => (l.AccountId, l.CostCenterId, l.DepartmentId, l.BranchId, l.ProjectId))
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BudgetedAmount));

        // Nothing this entry touches is budgeted at all -- the common case, and cheapest to bail
        // out of before running the two heavier queries below.
        if (budgetedByKey.Count == 0)
            return null;

        var actualByKey = (await dbContext.JournalEntryLines.AsNoTracking()
                .Where(l => touchedAccountIds.Contains(l.AccountId) && resolution.PostedEntryIds.Contains(l.JournalEntryId))
                .Select(l => new { l.AccountId, l.CostCenterId, l.DepartmentId, l.BranchId, l.ProjectId, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount })
                .ToListAsync(cancellationToken))
            .GroupBy(l => (l.AccountId, l.CostCenterId, l.DepartmentId, l.BranchId, l.ProjectId))
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var thisEntryByKey = journalEntry.Lines
            .GroupBy(l => (l.AccountId, l.CostCenterId, l.DepartmentId, l.BranchId, l.ProjectId))
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.BaseCurrencyDebitAmount), Credit: g.Sum(l => l.BaseCurrencyCreditAmount)));

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => touchedAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var (key, budgetedAmount) in budgetedByKey)
        {
            var account = accountsById[key.AccountId];
            var actual = actualByKey.GetValueOrDefault(key);
            var thisEntry = thisEntryByKey.GetValueOrDefault(key);

            var projectedActual = account.NormalBalance == NormalBalance.Debit
                ? actual.Debit + thisEntry.Debit - actual.Credit - thisEntry.Credit
                : actual.Credit + thisEntry.Credit - actual.Debit - thisEntry.Debit;

            if (projectedActual > budgetedAmount)
            {
                return Error.Validation(
                    "JournalEntry.BudgetExceeded",
                    $"Posting this entry would bring {account.Code}'s fiscal-year-to-date activity to {projectedActual:0.####}, " +
                    $"exceeding its budgeted {budgetedAmount:0.####}.");
            }
        }

        return null;
    }
}
