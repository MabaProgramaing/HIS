using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.GetReviewById;

public sealed class GetReviewByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetReviewByIdQuery, Result<PerformanceReviewDto>>
{
    public async Task<Result<PerformanceReviewDto>> Handle(GetReviewByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.PerformanceReviews.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join c in dbContext.PerformanceReviewCycles.AsNoTracking() on r.CycleId equals c.Id
            join rv in dbContext.Employees.AsNoTracking() on r.ReviewerId equals rv.Id
            select new PerformanceReviewDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.CycleId, c.Name,
                r.ReviewerId, rv.Name.FirstName + " " + rv.Name.LastName, r.ReviewType.ToString(),
                r.PeriodStart, r.PeriodEnd, r.Status.ToString(), r.GoalsScore, r.CompetenciesScore,
                r.BehaviorScore, r.AttendanceScore, r.OverallScore, r.ManagerComments, r.EmployeeComments,
                r.SubmittedAt, r.AcknowledgedAt, r.CreatedAt,
                r.SelfGoalsScore, r.SelfCompetenciesScore, r.SelfBehaviorScore, r.SelfAttendanceScore,
                r.SelfAssessmentComments, r.SelfAssessmentSkipped, r.SelfAssessmentSubmittedAt, r.CalibrationCompletedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PerformanceReviewDto>(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
