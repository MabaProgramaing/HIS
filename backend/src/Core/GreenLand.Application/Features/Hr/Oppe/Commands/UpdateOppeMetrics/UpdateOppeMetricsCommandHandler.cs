using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.UpdateOppeMetrics;

public sealed class UpdateOppeMetricsCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateOppeMetricsCommand, Result>
{
    public async Task<Result> Handle(UpdateOppeMetricsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OppeEvaluation>();
        var evaluation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (evaluation is null)
            return Result.Failure(Error.NotFound("OppeEvaluation.NotFound", $"OPPE evaluation '{request.Id}' was not found."));

        if (evaluation.Status != OppeStatus.InProgress)
            return Result.Failure(Error.Conflict("OppeEvaluation.NotInProgress", "Only an in-progress evaluation can be updated."));

        evaluation.UpdateMetrics(request.MetricsSummary, request.Notes);

        repository.Update(evaluation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
