using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalesTargets;

public sealed class ListSalesTargetsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesTargetsQuery, Result<IReadOnlyList<SalesTargetDto>>>
{
    public async Task<Result<IReadOnlyList<SalesTargetDto>>> Handle(ListSalesTargetsQuery request, CancellationToken cancellationToken)
    {
        var targets = await dbContext.SalesTargets.AsNoTracking()
            .Where(t => t.SalespersonId == request.SalespersonId)
            .ToListAsync(cancellationToken);

        var fiscalPeriodIds = targets.Select(t => t.FiscalPeriodId).Distinct().ToList();
        var fiscalPeriodsById = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => fiscalPeriodIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var dtos = targets
            .OrderBy(t => fiscalPeriodsById[t.FiscalPeriodId])
            .Select(t => new SalesTargetDto(t.Id, t.SalespersonId, t.FiscalPeriodId, fiscalPeriodsById[t.FiscalPeriodId], t.TargetAmount))
            .ToList();

        return Result.Success<IReadOnlyList<SalesTargetDto>>(dtos);
    }
}
