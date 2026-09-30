using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Goals.Queries.ListGoals;

public sealed class ListGoalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGoalsQuery, Result<PagedResult<PerformanceGoalDto>>>
{
    public async Task<Result<PagedResult<PerformanceGoalDto>>> Handle(ListGoalsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PerformanceGoals.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(g => g.EmployeeId == request.EmployeeId);

        if (request.CycleId is not null)
            query = query.Where(g => g.CycleId == request.CycleId);

        if (request.Level is not null)
            query = query.Where(g => g.Level == request.Level);

        if (request.Status is not null)
            query = query.Where(g => g.Status == request.Status);

        var joined =
            from g in query
            join e in dbContext.Employees.AsNoTracking() on g.EmployeeId equals e.Id
            orderby g.CreatedAt descending, g.Id
            select new { g, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new PerformanceGoalDto(
                x.g.Id, x.g.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.g.CycleId, x.g.Level.ToString(),
                x.g.Description, x.g.Measurement, x.g.Target, x.g.Baseline, x.g.Weight, x.g.DueDate, x.g.Status.ToString(),
                x.g.ProgressPercent, x.g.LatestEvidence, x.g.ManagerRating, x.g.EmployeeRating, x.g.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceGoalDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
