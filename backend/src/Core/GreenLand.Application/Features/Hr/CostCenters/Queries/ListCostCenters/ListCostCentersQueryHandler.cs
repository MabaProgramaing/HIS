using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CostCenters.Queries.ListCostCenters;

public sealed class ListCostCentersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCostCentersQuery, Result<PagedResult<CostCenterDto>>>
{
    public async Task<Result<PagedResult<CostCenterDto>>> Handle(ListCostCentersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CostCenters.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(c => c.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(c => c.Code.Contains(search) || c.Name.Contains(search));
        }

        // OrderBy must run before the DTO-record projection below — EF Core cannot translate an
        // ORDER BY that references a constructed record's property (see 2026-08-24 HR progress notes).
        var joined = query
            .Join(dbContext.Facilities.AsNoTracking(), c => c.FacilityId, f => f.Id, (c, f) => new { CostCenter = c, FacilityName = f.Name })
            .OrderBy(x => x.CostCenter.Name).ThenBy(x => x.CostCenter.Id);

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CostCenterDto(
                x.CostCenter.Id, x.CostCenter.FacilityId, x.FacilityName, x.CostCenter.Code, x.CostCenter.Name,
                x.CostCenter.ArabicName, x.CostCenter.IsActive, x.CostCenter.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CostCenterDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
