using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ExtendPlan;

public sealed class ExtendPlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ExtendPlanCommand, Result>
{
    public async Task<Result> Handle(ExtendPlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceImprovementPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("PerformanceImprovementPlan.NotFound", $"Performance improvement plan '{request.Id}' was not found."));

        if (plan.Outcome != PipOutcome.InProgress)
            return Result.Failure(Error.Conflict("PerformanceImprovementPlan.NotInProgress", "Only an in-progress plan can be extended."));

        if (request.NewEndDate <= plan.EndDate)
            return Result.Failure(Error.Validation("PerformanceImprovementPlan.InvalidNewEndDate", "The new end date must be after the current end date."));

        plan.Extend(request.NewEndDate);
        repository.Update(plan);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
