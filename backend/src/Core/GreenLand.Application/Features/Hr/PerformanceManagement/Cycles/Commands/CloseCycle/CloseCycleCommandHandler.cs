using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CloseCycle;

public sealed class CloseCycleCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CloseCycleCommand, Result>
{
    public async Task<Result> Handle(CloseCycleCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceReviewCycle>();
        var cycle = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (cycle is null)
            return Result.Failure(Error.NotFound("PerformanceReviewCycle.NotFound", $"Performance review cycle '{request.Id}' was not found."));

        if (cycle.Status != PerformanceReviewCycleStatus.Active)
            return Result.Failure(Error.Conflict("PerformanceReviewCycle.NotActive", "Only an active cycle can be closed."));

        cycle.Close();
        repository.Update(cycle);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
