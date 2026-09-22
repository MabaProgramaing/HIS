using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets;

internal static class BudgetEditRules
{
    /// <summary>A budget that has been revised is history: changing it would rewrite what the revision replaced.</summary>
    public static Task<bool> IsSupersededAsync(IApplicationDbContext dbContext, Budget budget, CancellationToken cancellationToken) =>
        dbContext.Budgets.AsNoTracking().AnyAsync(b => b.Version == BudgetVersion.Revised && b.SourceBudgetId == budget.Id, cancellationToken);

    public static Error SupersededError(Budget budget) =>
        Error.Conflict("Budget.Superseded", $"Budget '{budget.Code}' has been replaced by a revision and can no longer be changed.");
}
