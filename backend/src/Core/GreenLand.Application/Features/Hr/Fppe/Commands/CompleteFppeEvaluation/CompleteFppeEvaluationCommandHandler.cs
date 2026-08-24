using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CompleteFppeEvaluation;

public sealed class CompleteFppeEvaluationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CompleteFppeEvaluationCommand, Result>
{
    public async Task<Result> Handle(CompleteFppeEvaluationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FppeEvaluation>();
        var evaluation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (evaluation is null)
            return Result.Failure(Error.NotFound("FppeEvaluation.NotFound", $"FPPE evaluation '{request.Id}' was not found."));

        if (evaluation.Status != FppeStatus.InProgress)
            return Result.Failure(Error.Conflict("FppeEvaluation.NotInProgress", "Only an in-progress evaluation can be completed."));

        evaluation.Complete(request.FinalDecision, request.ActualPeriodEnd);

        repository.Update(evaluation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
