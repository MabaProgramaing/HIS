using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Probation.Commands.RecordProbationReview;

public sealed class RecordProbationReviewCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordProbationReviewCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordProbationReviewCommand request, CancellationToken cancellationToken)
    {
        var recordRepository = unitOfWork.Repository<ProbationRecord>();

        var record = await recordRepository.GetByIdAsync(request.RecordId, cancellationToken);

        if (record is null)
            return Result.Failure<Guid>(Error.NotFound("Probation.NotFound", $"Probation record '{request.RecordId}' was not found."));

        if (!record.IsOpen)
            return Result.Failure<Guid>(Error.Conflict("Probation.AlreadyDecided", "This probation record has already reached a final decision."));

        var reviewerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.ReviewerId, cancellationToken);

        if (!reviewerExists)
            return Result.Failure<Guid>(Error.Validation("Probation.InvalidReviewer", "The specified reviewer does not exist."));

        if (request.Outcome == ProbationOutcome.ExtendProbation && request.NewEndDate is null)
            return Result.Failure<Guid>(Error.Validation("Probation.MissingNewEndDate", "A new end date is required when extending probation."));

        var review = ProbationReview.Create(
            record.Id, request.ReviewType, request.ReviewDate, request.ReviewerId, request.Rating, request.Notes, request.Outcome);

        var reviewRepository = unitOfWork.Repository<ProbationReview>();
        await reviewRepository.AddAsync(review, cancellationToken);

        if (request.Outcome is not null)
        {
            record.ApplyOutcome(request.Outcome.Value, request.NewEndDate);
            recordRepository.Update(record);

            if (request.Outcome == ProbationOutcome.TerminateEmployment)
            {
                var employeeRepository = unitOfWork.Repository<Employee>();
                var employee = await employeeRepository.GetByIdAsync(record.EmployeeId, cancellationToken);

                if (employee is not null && employee.EmploymentStatus is not (EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased))
                {
                    employee.ChangeStatus(EmploymentStatus.Terminated);
                    employeeRepository.Update(employee);

                    var positionRepository = unitOfWork.Repository<Position>();
                    var position = await positionRepository.GetByIdAsync(employee.CurrentPositionId, cancellationToken);

                    if (position is not null && position.Status is PositionStatus.Filled)
                    {
                        position.MarkVacant();
                        positionRepository.Update(position);
                    }
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(review.Id);
    }
}
