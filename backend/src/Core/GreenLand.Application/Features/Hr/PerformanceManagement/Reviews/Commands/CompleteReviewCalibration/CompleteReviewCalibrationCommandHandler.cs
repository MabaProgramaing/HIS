using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CompleteReviewCalibration;

public sealed class CompleteReviewCalibrationCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteReviewCalibrationCommand, Result>
{
    public async Task<Result> Handle(CompleteReviewCalibrationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReview>();
        var review = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.Calibration)
            return Result.Failure(Error.Conflict("PerformanceReview.NotAwaitingCalibration", "Only a review awaiting calibration can have calibration completed."));

        review.CompleteCalibration(dateTimeProvider.UtcNow);
        repository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
