using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalManagerRating;

public sealed class SetGoalManagerRatingCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetGoalManagerRatingCommand, Result>
{
    public async Task<Result> Handle(SetGoalManagerRatingCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (goal is null)
            return Result.Failure(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."));

        goal.SetManagerRating(request.Rating);
        repository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
