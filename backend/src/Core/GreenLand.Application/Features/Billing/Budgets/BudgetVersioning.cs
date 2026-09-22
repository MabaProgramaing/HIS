using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Budgets;

/// <summary>
/// Which budgets count for control and reporting (spec §52-54). A revision replaces the budget it revises, so the revised one
/// stops counting the moment the revision exists; a forecast never counts. Left alone, an original and its revision would both
/// be summed by Budget Control and every account would appear to have twice its budget.
/// </summary>
public static class BudgetVersioning
{
    /// <summary>Budgets that have been replaced by a revision.</summary>
    public static HashSet<Guid> SupersededIds(IEnumerable<Budget> budgets) =>
        budgets.Where(b => b.Version == BudgetVersion.Revised && b.SourceBudgetId is not null)
            .Select(b => b.SourceBudgetId!.Value)
            .ToHashSet();

    /// <summary>The budgets whose lines Budget Control adds up: everything except forecasts and what has been revised away.</summary>
    public static HashSet<Guid> ControllingIds(IReadOnlyCollection<Budget> budgets)
    {
        var superseded = SupersededIds(budgets);

        return budgets.Where(b => b.Version != BudgetVersion.Forecast && !superseded.Contains(b.Id)).Select(b => b.Id).ToHashSet();
    }
}
