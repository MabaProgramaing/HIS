using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.CompleteOppeEvaluation;

public sealed class CompleteOppeEvaluationCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteOppeEvaluationCommand, Result>
{
    public async Task<Result> Handle(CompleteOppeEvaluationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OppeEvaluation>();
        var evaluation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (evaluation is null)
            return Result.Failure(Error.NotFound("OppeEvaluation.NotFound", $"OPPE evaluation '{request.Id}' was not found."));

        if (evaluation.Status != OppeStatus.InProgress)
            return Result.Failure(Error.Conflict("OppeEvaluation.NotInProgress", "Only an in-progress evaluation can be completed."));

        var reviewerExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ReviewerId, cancellationToken) is not null;

        if (!reviewerExists)
            return Result.Failure(Error.Validation("OppeEvaluation.InvalidReviewer", "The specified reviewer does not exist."));

        evaluation.Complete(request.ReviewerId, request.OverallResult, dateTimeProvider.UtcNow);

        repository.Update(evaluation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
