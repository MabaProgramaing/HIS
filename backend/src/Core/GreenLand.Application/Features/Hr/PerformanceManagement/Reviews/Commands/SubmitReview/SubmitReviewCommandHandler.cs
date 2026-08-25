using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitReview;

/// <summary>
/// Loads the review's own <see cref="PerformanceReviewCycle"/> to pass its four snapshotted weights into
/// <see cref="PerformanceReview.Submit"/> -- a later edit to the cycle's weights must never retroactively
/// change an already-submitted review's <see cref="PerformanceReview.OverallScore"/>.
/// </summary>
public sealed class SubmitReviewCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitReviewCommand, Result>
{
    public async Task<Result> Handle(SubmitReviewCommand request, CancellationToken cancellationToken)
    {
        var reviewRepository = unitOfWork.Repository<PerformanceReview>();
        var review = await reviewRepository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.InProgress)
            return Result.Failure(Error.Conflict("PerformanceReview.NotInProgress", "Only an in-progress review can be submitted."));

        if (review.GoalsScore is null || review.CompetenciesScore is null || review.BehaviorScore is null || review.AttendanceScore is null)
            return Result.Failure(Error.Conflict("PerformanceReview.ScoresIncomplete", "All four component scores must be recorded before submitting."));

        var cycle = await unitOfWork.Repository<PerformanceReviewCycle>().GetByIdAsync(review.CycleId, cancellationToken);

        if (cycle is null)
            return Result.Failure(Error.NotFound("PerformanceReviewCycle.NotFound", $"Performance review cycle '{review.CycleId}' was not found."));

        review.Submit(cycle.GoalsWeight, cycle.CompetenciesWeight, cycle.BehaviorWeight, cycle.AttendanceWeight, dateTimeProvider.UtcNow);
        reviewRepository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
