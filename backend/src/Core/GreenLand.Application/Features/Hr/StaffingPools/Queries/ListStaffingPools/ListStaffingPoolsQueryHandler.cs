using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.ListStaffingPools;

public sealed class ListStaffingPoolsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListStaffingPoolsQuery, Result<PagedResult<StaffingPoolDto>>>
{
    public async Task<Result<PagedResult<StaffingPoolDto>>> Handle(ListStaffingPoolsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.StaffingPools.AsNoTracking();

        if (request.IsActive is not null)
            query = query.Where(p => p.IsActive == request.IsActive);

        query = query.OrderBy(p => p.Name).ThenBy(p => p.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(p => new StaffingPoolDto(p.Id, p.Name, p.Description, p.IsActive, p.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<StaffingPoolDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
