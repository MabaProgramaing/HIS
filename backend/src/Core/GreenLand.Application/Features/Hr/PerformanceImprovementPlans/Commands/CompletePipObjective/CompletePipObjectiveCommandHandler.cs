using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CompletePipObjective;

/// <summary>Also confirms the parent plan is still open (InProgress/Extended) before completing an
/// objective, for the same cross-entity-consistency reason <c>AddPipObjectiveCommandHandler</c> applies.</summary>
public sealed class CompletePipObjectiveCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompletePipObjectiveCommand, Result>
{
    public async Task<Result> Handle(CompletePipObjectiveCommand request, CancellationToken cancellationToken)
    {
        var objectiveRepository = unitOfWork.Repository<PipObjective>();
        var objective = await objectiveRepository.GetByIdAsync(request.Id, cancellationToken);

        if (objective is null)
            return Result.Failure(Error.NotFound("PipObjective.NotFound", $"PIP objective '{request.Id}' was not found."));

        if (objective.Status != PipObjectiveStatus.Open)
            return Result.Failure(Error.Conflict("PipObjective.AlreadyCompleted", "This objective is already completed."));

        var plan = await unitOfWork.Repository<PerformanceImprovementPlan>().GetByIdAsync(objective.PlanId, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("PerformanceImprovementPlan.NotFound", $"Performance improvement plan '{objective.PlanId}' was not found."));

        if (plan.Outcome is not (PipOutcome.InProgress or PipOutcome.Extended))
            return Result.Failure(Error.Conflict("PerformanceImprovementPlan.Closed", "Cannot complete objectives on a closed plan."));

        objective.Complete(dateTimeProvider.UtcNow);
        objectiveRepository.Update(objective);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
