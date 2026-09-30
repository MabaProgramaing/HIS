using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgetLines;

public sealed class ListBudgetLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBudgetLinesQuery, Result<IReadOnlyList<BudgetLineDto>>>
{
    public async Task<Result<IReadOnlyList<BudgetLineDto>>> Handle(ListBudgetLinesQuery request, CancellationToken cancellationToken)
    {
        var lines = await dbContext.BudgetLines.AsNoTracking()
            .Where(l => l.BudgetId == request.BudgetId)
            .ToListAsync(cancellationToken);

        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Code, cancellationToken);

        var costCenterIds = lines.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();
        var costCentersById = await dbContext.BillingCostCenters.AsNoTracking()
            .Where(c => costCenterIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var departmentIds = lines.Where(l => l.DepartmentId is not null).Select(l => l.DepartmentId!.Value).Distinct().ToList();
        var departmentsById = await dbContext.Departments.AsNoTracking()
            .Where(d => departmentIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Code, cancellationToken);

        var branchIds = lines.Where(l => l.BranchId is not null).Select(l => l.BranchId!.Value).Distinct().ToList();
        var branchesById = await dbContext.Branches.AsNoTracking()
            .Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Code, cancellationToken);

        var projectIds = lines.Where(l => l.ProjectId is not null).Select(l => l.ProjectId!.Value).Distinct().ToList();
        var projectsById = await dbContext.Projects.AsNoTracking()
            .Where(p => projectIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Code, cancellationToken);

        var fiscalPeriodIds = lines.Select(l => l.FiscalPeriodId).Distinct().ToList();
        var fiscalPeriodsById = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => fiscalPeriodIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var dtos = lines
            .OrderBy(l => fiscalPeriodsById[l.FiscalPeriodId])
            .ThenBy(l => accountsById[l.AccountId])
            .Select(l => new BudgetLineDto(
                l.Id, l.BudgetId, l.AccountId, accountsById[l.AccountId],
                l.CostCenterId, l.CostCenterId is { } ccId ? costCentersById[ccId] : null,
                l.FiscalPeriodId, fiscalPeriodsById[l.FiscalPeriodId], l.BudgetedAmount,
                l.DepartmentId, l.DepartmentId is { } dId ? departmentsById[dId] : null,
                l.BranchId, l.BranchId is { } brId ? branchesById[brId] : null,
                l.ProjectId, l.ProjectId is { } pId ? projectsById[pId] : null))
            .ToList();

        return Result.Success<IReadOnlyList<BudgetLineDto>>(dtos);
    }
}
