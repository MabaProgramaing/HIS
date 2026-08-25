using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.AcknowledgeReview;

public sealed class AcknowledgeReviewCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeReviewCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReview>();
        var review = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("PerformanceReview.NotFound", $"Performance review '{request.Id}' was not found."));

        if (review.Status != PerformanceReviewStatus.Submitted)
            return Result.Failure(Error.Conflict("PerformanceReview.NotSubmitted", "Only a submitted review can be acknowledged."));

        review.Acknowledge(request.EmployeeComments, dateTimeProvider.UtcNow);
        repository.Update(review);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
