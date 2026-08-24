using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.UpdatePlan;

public sealed class UpdatePlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdatePlanCommand, Result>
{
    public async Task<Result> Handle(UpdatePlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CareerDevelopmentPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("CareerDevelopmentPlan.NotFound", $"Career development plan '{request.Id}' was not found."));

        if (plan.Status != CareerDevelopmentPlanStatus.Active)
            return Result.Failure(Error.Conflict("CareerDevelopmentPlan.NotActive", "Only an active plan can be edited."));

        if (request.TargetPositionId is not null
            && await unitOfWork.Repository<Position>().GetByIdAsync(request.TargetPositionId.Value, cancellationToken) is null)
        {
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.TargetPositionId}' was not found."));
        }

        plan.Update(request.CareerGoal, request.TargetPositionId, request.Notes);

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
