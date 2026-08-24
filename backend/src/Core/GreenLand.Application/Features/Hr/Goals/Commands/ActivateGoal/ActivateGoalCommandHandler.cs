using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Goals.Commands.ActivateGoal;

public sealed class ActivateGoalCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ActivateGoalCommand, Result>
{
    public async Task<Result> Handle(ActivateGoalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (goal is null)
            return Result.Failure(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.Id}' was not found."));

        if (goal.Status != PerformanceGoalStatus.Draft)
            return Result.Failure(Error.Conflict("PerformanceGoal.NotDraft", "Only a draft goal can be activated."));

        goal.Activate();
        repository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
