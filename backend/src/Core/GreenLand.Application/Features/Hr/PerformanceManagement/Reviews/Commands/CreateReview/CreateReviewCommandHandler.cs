using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.CreateReview;

public sealed class CreateReviewCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateReviewCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateReviewCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var cycleExists = await dbContext.PerformanceReviewCycles.AsNoTracking().AnyAsync(c => c.Id == request.CycleId, cancellationToken);

        if (!cycleExists)
            return Result.Failure<Guid>(Error.Validation("PerformanceReview.InvalidCycle", "The specified performance review cycle does not exist."));

        var reviewerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ReviewerId, cancellationToken);

        if (!reviewerExists)
            return Result.Failure<Guid>(Error.Validation("PerformanceReview.InvalidReviewer", "The specified reviewer does not exist."));

        var review = PerformanceReview.Create(
            request.EmployeeId, request.CycleId, request.ReviewerId, request.ReviewType, request.PeriodStart, request.PeriodEnd);

        await unitOfWork.Repository<PerformanceReview>().AddAsync(review, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(review.Id);
    }
}
