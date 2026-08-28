using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.ProfitCenters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Queries.ListProfitCenters;

public sealed class ListProfitCentersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProfitCentersQuery, Result<IReadOnlyList<ProfitCenterDto>>>
{
    public async Task<Result<IReadOnlyList<ProfitCenterDto>>> Handle(ListProfitCentersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProfitCenters.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var profitCenters = await query
            .OrderBy(p => p.Code)
            .Select(p => new ProfitCenterDto(p.Id, p.Code, p.Name, p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ProfitCenterDto>>(profitCenters);
    }
}
