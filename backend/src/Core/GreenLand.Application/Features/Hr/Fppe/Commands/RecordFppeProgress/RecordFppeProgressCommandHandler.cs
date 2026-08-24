using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.RecordFppeProgress;

public sealed class RecordFppeProgressCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordFppeProgressCommand, Result>
{
    public async Task<Result> Handle(RecordFppeProgressCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FppeEvaluation>();
        var evaluation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (evaluation is null)
            return Result.Failure(Error.NotFound("FppeEvaluation.NotFound", $"FPPE evaluation '{request.Id}' was not found."));

        if (evaluation.Status != FppeStatus.InProgress)
            return Result.Failure(Error.Conflict("FppeEvaluation.NotInProgress", "Only an in-progress evaluation can record progress."));

        if (request.CasesReviewed < evaluation.CasesReviewed)
            return Result.Failure(Error.Validation("FppeEvaluation.CasesReviewedCannotDecrease", "Cases reviewed cannot decrease."));

        evaluation.RecordProgress(request.CasesReviewed, request.Results, request.Conditions);

        repository.Update(evaluation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
