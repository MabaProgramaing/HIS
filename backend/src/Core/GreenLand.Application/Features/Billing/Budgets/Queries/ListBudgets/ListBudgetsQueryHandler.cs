using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgets;

public sealed class ListBudgetsQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<ListBudgetsQuery, Result<IReadOnlyList<BudgetDto>>>
{
    public async Task<Result<IReadOnlyList<BudgetDto>>> Handle(ListBudgetsQuery request, CancellationToken cancellationToken)
    {
        var budgets = await dbContext.Budgets.AsNoTracking().OrderBy(b => b.Code).ToListAsync(cancellationToken);

        var fiscalYearIds = budgets.Select(b => b.FiscalYearId).Distinct().ToList();
        var fiscalYearsById = await dbContext.FiscalYears.AsNoTracking()
            .Where(y => fiscalYearIds.Contains(y.Id))
            .ToDictionaryAsync(y => y.Id, y => y.Code, cancellationToken);

        var superseded = BudgetVersioning.SupersededIds(budgets);
        var controlling = BudgetVersioning.ControllingIds(budgets);

        var dtos = budgets
            .Select(b => new BudgetDto(
                b.Id, b.Code, b.Name, b.FiscalYearId, fiscalYearsById[b.FiscalYearId], b.Version.ToString(),
                b.SourceBudgetId, superseded.Contains(b.Id), controlling.Contains(b.Id)))
            .ToList();

        return Result.Success<IReadOnlyList<BudgetDto>>(dtos);
    }
}
