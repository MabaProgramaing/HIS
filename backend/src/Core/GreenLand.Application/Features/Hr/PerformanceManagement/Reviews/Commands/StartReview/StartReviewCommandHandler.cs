using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.StartReview;

public sealed class StartReviewCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<StartReviewCommand, Result>
{
    public async Task<Result> Handle(StartReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReview>();
        var review = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.Draft)
            return Result.Failure(Error.Conflict("PerformanceReview.NotDraft", "Only a draft review can be started."));

        review.Start();
        repository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
