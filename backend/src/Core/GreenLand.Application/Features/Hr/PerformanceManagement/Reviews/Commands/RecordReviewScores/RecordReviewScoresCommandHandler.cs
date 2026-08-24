using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.RecordReviewScores;

public sealed class RecordReviewScoresCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<RecordReviewScoresCommand, Result>
{
    public async Task<Result> Handle(RecordReviewScoresCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReview>();
        var review = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.InProgress)
            return Result.Failure(Error.Conflict("PerformanceReview.NotInProgress", "Only an in-progress review can have scores recorded."));

        review.RecordScores(request.GoalsScore, request.CompetenciesScore, request.BehaviorScore, request.AttendanceScore, request.ManagerComments);
        repository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
