using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CostCenters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CostCenters.Queries.ListCostCenters;

public sealed class ListCostCentersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCostCentersQuery, Result<IReadOnlyList<CostCenterDto>>>
{
    public async Task<Result<IReadOnlyList<CostCenterDto>>> Handle(ListCostCentersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BillingCostCenters.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var costCenters = await query
            .OrderBy(c => c.Code)
            .Select(c => new CostCenterDto(c.Id, c.Code, c.Name, c.ParentCostCenterId, c.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CostCenterDto>>(costCenters);
    }
}
