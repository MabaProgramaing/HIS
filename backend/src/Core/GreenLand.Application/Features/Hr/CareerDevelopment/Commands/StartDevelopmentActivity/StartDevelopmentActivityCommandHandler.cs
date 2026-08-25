using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.StartDevelopmentActivity;

public sealed class StartDevelopmentActivityCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<StartDevelopmentActivityCommand, Result>
{
    public async Task<Result> Handle(StartDevelopmentActivityCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DevelopmentActivity>();
        var activity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (activity is null)
            return Result.Failure(Error.NotFound("DevelopmentActivity.NotFound", $"Development activity '{request.Id}' was not found."));

        if (activity.Status != DevelopmentActivityStatus.Planned)
            return Result.Failure(Error.Conflict("DevelopmentActivity.NotPlanned", "Only a planned activity can be started."));

        var plan = await unitOfWork.Repository<CareerDevelopmentPlan>().GetByIdAsync(activity.PlanId, cancellationToken);

        if (plan is null || plan.Status != CareerDevelopmentPlanStatus.Active)
            return Result.Failure(Error.Conflict("CareerDevelopmentPlan.NotActive", "Cannot start activities on a plan that is not active."));

        activity.Start();

        repository.Update(activity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
