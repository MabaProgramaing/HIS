using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.MarkPlanAchieved;

public sealed class MarkPlanAchievedCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<MarkPlanAchievedCommand, Result>
{
    public async Task<Result> Handle(MarkPlanAchievedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CareerDevelopmentPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("CareerDevelopmentPlan.NotFound", $"Career development plan '{request.Id}' was not found."));

        if (plan.Status != CareerDevelopmentPlanStatus.Active)
            return Result.Failure(Error.Conflict("CareerDevelopmentPlan.NotActive", "Only an active plan can be marked achieved."));

        plan.MarkAchieved();

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
