using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.ListReviews;

public sealed class ListReviewsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListReviewsQuery, Result<PagedResult<PerformanceReviewDto>>>
{
    public async Task<Result<PagedResult<PerformanceReviewDto>>> Handle(ListReviewsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PerformanceReviews.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.CycleId is not null)
            query = query.Where(r => r.CycleId == request.CycleId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var joined =
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join c in dbContext.PerformanceReviewCycles.AsNoTracking() on r.CycleId equals c.Id
            join rv in dbContext.Employees.AsNoTracking() on r.ReviewerId equals rv.Id
            // Order by Id (time-ordered GUID v7) not CreatedAt -- the SQLite test fixture cannot
            // ORDER BY a DateTimeOffset column, and Id preserves creation order anyway.
            orderby r.Id descending
            select new { r, e, c, rv };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new PerformanceReviewDto(
                x.r.Id, x.r.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.r.CycleId, x.c.Name,
                x.r.ReviewerId, x.rv.Name.FirstName + " " + x.rv.Name.LastName, x.r.ReviewType.ToString(),
                x.r.PeriodStart, x.r.PeriodEnd, x.r.Status.ToString(), x.r.GoalsScore, x.r.CompetenciesScore,
                x.r.BehaviorScore, x.r.AttendanceScore, x.r.OverallScore, x.r.ManagerComments, x.r.EmployeeComments,
                x.r.SubmittedAt, x.r.AcknowledgedAt, x.r.CreatedAt,
                x.r.SelfGoalsScore, x.r.SelfCompetenciesScore, x.r.SelfBehaviorScore, x.r.SelfAttendanceScore,
                x.r.SelfAssessmentComments, x.r.SelfAssessmentSkipped, x.r.SelfAssessmentSubmittedAt, x.r.CalibrationCompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PerformanceReviewDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
