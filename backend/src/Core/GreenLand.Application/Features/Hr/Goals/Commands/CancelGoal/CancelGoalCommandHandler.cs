using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CancelGoal;

public sealed class CancelGoalCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelGoalCommand, Result>
{
    public async Task<Result> Handle(CancelGoalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (goal is null)
            return Result.Failure(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."));

        if (goal.Status is PerformanceGoalStatus.Completed or PerformanceGoalStatus.Cancelled)
            return Result.Failure(Error.Conflict("PerformanceGoal.AlreadyClosed", "A completed or already-cancelled goal cannot be cancelled."));

        goal.Cancel();
        repository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
