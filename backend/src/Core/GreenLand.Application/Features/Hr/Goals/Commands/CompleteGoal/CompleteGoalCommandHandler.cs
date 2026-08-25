using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CompleteGoal;

public sealed class CompleteGoalCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CompleteGoalCommand, Result>
{
    public async Task<Result> Handle(CompleteGoalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (goal is null)
            return Result.Failure(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."));

        if (goal.Status != PerformanceGoalStatus.Active)
            return Result.Failure(Error.Conflict("PerformanceGoal.NotActive", "Only an active goal can be completed."));

        goal.Complete();
        repository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
