using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Performance;

public sealed record MssListTeamPerformanceReviewsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<PerformanceReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamPerformanceReviewsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamPerformanceReviewsQuery, Result<PagedResult<PerformanceReviewDto>>>
{
    public async Task<Result<PagedResult<PerformanceReviewDto>>> Handle(MssListTeamPerformanceReviewsQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<PerformanceReviewDto>>(teamResult.FirstError);

        var teamIds = teamResult.Value.DirectReportEmployeeIds;

        var joined =
            from r in dbContext.PerformanceReviews.AsNoTracking()
            where teamIds.Contains(r.EmployeeId)
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join c in dbContext.PerformanceReviewCycles.AsNoTracking() on r.CycleId equals c.Id
            join rv in dbContext.Employees.AsNoTracking() on r.ReviewerId equals rv.Id
            // Order by Id (time-ordered GUID v7) not CreatedAt -- the SQLite test fixture cannot
            // ORDER BY a DateTimeOffset column, and Id preserves creation order anyway.
            orderby r.Id descending
            select new { r, e, c, rv };

        var totalCount = await joined.CountAsync(cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var items = await joined
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PerformanceReviewDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.CycleId, x.c.Name,
                x.r.ReviewerId, x.rv.Name.FirstName + " " + x.rv.Name.LastName, x.r.ReviewType.ToString(),
                x.r.PeriodStart, x.r.PeriodEnd, x.r.Status.ToString(), x.r.GoalsScore, x.r.CompetenciesScore,
                x.r.BehaviorScore, x.r.AttendanceScore, x.r.OverallScore, x.r.ManagerComments, x.r.EmployeeComments,
                x.r.SubmittedAt, x.r.AcknowledgedAt, x.r.CreatedAt,
                x.r.SelfGoalsScore, x.r.SelfCompetenciesScore, x.r.SelfBehaviorScore, x.r.SelfAttendanceScore,
                x.r.SelfAssessmentComments, x.r.SelfAssessmentSkipped, x.r.SelfAssessmentSubmittedAt, x.r.CalibrationCompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceReviewDto>(items, totalCount, pageNumber, pageSize));
    }
}
