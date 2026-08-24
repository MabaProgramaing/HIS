using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.AddPipObjective;

/// <summary>
/// <see cref="PipObjective.Create"/> has no knowledge of its parent plan's <see cref="PerformanceImprovementPlan.Outcome"/>
/// -- this handler loads the plan and prechecks it is still open (InProgress/Extended) before adding an
/// objective, since a closed (Successful/Unsuccessful) plan should never gain new objectives.
/// </summary>
public sealed class AddPipObjectiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<AddPipObjectiveCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPipObjectiveCommand request, CancellationToken cancellationToken)
    {
        var plan = await unitOfWork.Repository<PerformanceImprovementPlan>().GetByIdAsync(request.PlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("PerformanceImprovementPlan.NotFound", $"Performance improvement plan '{request.PlanId}' was not found."));

        if (plan.Outcome is not (PipOutcome.InProgress or PipOutcome.Extended))
            return Result.Failure<Guid>(Error.Conflict("PerformanceImprovementPlan.Closed", "Cannot add objectives to a closed plan."));

        var objective = PipObjective.Create(request.PlanId, request.Description, request.TargetDate);

        await unitOfWork.Repository<PipObjective>().AddAsync(objective, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(objective.Id);
    }
}
