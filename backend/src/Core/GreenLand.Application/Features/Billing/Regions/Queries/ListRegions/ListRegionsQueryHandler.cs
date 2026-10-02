using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Regions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Regions.Queries.ListRegions;

public sealed class ListRegionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRegionsQuery, Result<IReadOnlyList<RegionDto>>>
{
    public async Task<Result<IReadOnlyList<RegionDto>>> Handle(ListRegionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Regions.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new RegionDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RegionDto>>(items);
    }
}
