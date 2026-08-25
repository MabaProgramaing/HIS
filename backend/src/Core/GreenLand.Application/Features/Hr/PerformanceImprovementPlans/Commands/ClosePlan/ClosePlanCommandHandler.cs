using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ClosePlan;

/// <summary>
/// Translates the boundary-safe <see cref="ClosePlanCommand.Successful"/> bool into a
/// <see cref="PipOutcome"/> so a caller can never pass an invalid close target (InProgress/Extended) at the
/// API boundary, then independently loads the plan's <see cref="PipObjective"/> children to answer the
/// "any open objectives?" question <see cref="PerformanceImprovementPlan.Close"/> itself cannot -- it holds
/// no reference to them.
/// </summary>
public sealed class ClosePlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ClosePlanCommand, Result>
{
    public async Task<Result> Handle(ClosePlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PerformanceImprovementPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("PerformanceImprovementPlan.NotFound", $"Performance improvement plan '{request.Id}' was not found."));

        if (plan.Outcome is not (PipOutcome.InProgress or PipOutcome.Extended))
            return Result.Failure(Error.Conflict("PerformanceImprovementPlan.AlreadyClosed", "Only an in-progress or extended plan can be closed."));

        var translatedOutcome = request.Successful ? PipOutcome.Successful : PipOutcome.Unsuccessful;

        var hasOpenObjectives = await dbContext.PipObjectives.AsNoTracking()
            .AnyAsync(o => o.PlanId == request.Id && o.Status == PipObjectiveStatus.Open, cancellationToken);

        if (translatedOutcome == PipOutcome.Successful && hasOpenObjectives)
            return Result.Failure(Error.Conflict("PerformanceImprovementPlan.OpenObjectives", "Cannot close a plan as Successful while objectives are still open."));

        plan.Close(translatedOutcome, request.ClosureNotes, hasOpenObjectives, dateTimeProvider.UtcNow);
        repository.Update(plan);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
