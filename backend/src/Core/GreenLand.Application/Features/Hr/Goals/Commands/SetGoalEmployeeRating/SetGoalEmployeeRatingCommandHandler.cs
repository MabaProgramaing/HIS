using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalEmployeeRating;

public sealed class SetGoalEmployeeRatingCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetGoalEmployeeRatingCommand, Result>
{
    public async Task<Result> Handle(SetGoalEmployeeRatingCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (goal is null)
            return Result.Failure(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."));

        goal.SetEmployeeRating(request.Rating);
        repository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
