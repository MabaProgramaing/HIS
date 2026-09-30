using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Queries.ListCycles;

public sealed class ListCyclesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCyclesQuery, Result<PagedResult<PerformanceReviewCycleDto>>>
{
    public async Task<Result<PagedResult<PerformanceReviewCycleDto>>> Handle(ListCyclesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PerformanceReviewCycles.AsNoTracking();

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        query = query.OrderByDescending(c => c.StartDate).ThenBy(c => c.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(c => new PerformanceReviewCycleDto(
                c.Id, c.Name, c.StartDate, c.EndDate, c.Status.ToString(),
                c.GoalsWeight, c.CompetenciesWeight, c.BehaviorWeight, c.AttendanceWeight, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceReviewCycleDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
