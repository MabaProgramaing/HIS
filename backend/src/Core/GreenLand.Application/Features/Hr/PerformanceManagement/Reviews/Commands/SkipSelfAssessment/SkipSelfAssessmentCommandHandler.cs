using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SkipSelfAssessment;

public sealed class SkipSelfAssessmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SkipSelfAssessmentCommand, Result>
{
    public async Task<Result> Handle(SkipSelfAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReview>();
        var review = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.SelfReview)
            return Result.Failure(Error.Conflict("PerformanceReview.NotAwaitingSelfReview", "Only a review awaiting self-review can skip it."));

        review.SkipSelfAssessment();
        repository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
