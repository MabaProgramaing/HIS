using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.UpdateCycleWeights;

public sealed class UpdateCycleWeightsCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateCycleWeightsCommand, Result>
{
    public async Task<Result> Handle(UpdateCycleWeightsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReviewCycle>();
        var cycle = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (cycle is null)
            return Result.Failure(Error.NotFound("PerformanceReviewCycle.NotFound", $"Performance review cycle '{request.Id}' was not found."));

        if (cycle.Status != PerformanceReviewCycleStatus.Draft)
            return Result.Failure(Error.Conflict("PerformanceReviewCycle.NotDraft", "Only a draft cycle's weights can be edited."));

        cycle.UpdateWeights(request.GoalsWeight, request.CompetenciesWeight, request.BehaviorWeight, request.AttendanceWeight);
        repository.Update(cycle);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
