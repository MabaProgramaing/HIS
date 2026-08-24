using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CompleteDevelopmentActivity;

public sealed class CompleteDevelopmentActivityCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteDevelopmentActivityCommand, Result>
{
    public async Task<Result> Handle(CompleteDevelopmentActivityCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DevelopmentActivity>();
        var activity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (activity is null)
            return Result.Failure(Error.NotFound("DevelopmentActivity.NotFound", $"Development activity '{request.Id}' was not found."));

        if (activity.Status is not (DevelopmentActivityStatus.Planned or DevelopmentActivityStatus.InProgress))
            return Result.Failure(Error.Conflict("DevelopmentActivity.AlreadyCompleted", "This activity has already been completed."));

        var plan = await unitOfWork.Repository<CareerDevelopmentPlan>().GetByIdAsync(activity.PlanId, cancellationToken);

        if (plan is null || plan.Status != CareerDevelopmentPlanStatus.Active)
            return Result.Failure(Error.Conflict("CareerDevelopmentPlan.NotActive", "Cannot complete activities on a plan that is not active."));

        activity.Complete(dateTimeProvider.UtcNow);

        repository.Update(activity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
