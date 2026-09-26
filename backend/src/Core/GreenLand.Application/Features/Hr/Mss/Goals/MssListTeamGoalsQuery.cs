using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Goals;

public sealed record MssListTeamGoalsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<PerformanceGoalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamGoalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamGoalsQuery, Result<PagedResult<PerformanceGoalDto>>>
{
    public async Task<Result<PagedResult<PerformanceGoalDto>>> Handle(MssListTeamGoalsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<PerformanceGoalDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var joined =
            from g in dbContext.PerformanceGoals.AsNoTracking()
            where teamIds.Contains(g.EmployeeId)
            join e in dbContext.Employees.AsNoTracking() on g.EmployeeId equals e.Id
            orderby g.CreatedAt descending, g.Id
            select new { g, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var items = await joined
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PerformanceGoalDto(
                x.g.Id, x.g.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.g.CycleId, x.g.Level.ToString(),
                x.g.Description, x.g.Measurement, x.g.Target, x.g.Baseline, x.g.Weight, x.g.DueDate, x.g.Status.ToString(),
                x.g.ProgressPercent, x.g.LatestEvidence, x.g.ManagerRating, x.g.EmployeeRating, x.g.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceGoalDto>(items, totalCount, pageNumber, pageSize));
    }
}
