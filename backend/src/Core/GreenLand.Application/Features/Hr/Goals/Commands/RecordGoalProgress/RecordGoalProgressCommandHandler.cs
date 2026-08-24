using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Goals.Commands.RecordGoalProgress;

/// <summary>Appends a <see cref="GoalProgressUpdate"/> ledger entry and folds it into the goal's
/// current-state fields in the same transaction -- the same append-only-ledger-plus-current-state-projection
/// shape <c>RecordCompetencyAssessmentCommandHandler</c> established for <see cref="EmployeeCompetency"/>.</summary>
public sealed class RecordGoalProgressCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordGoalProgressCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordGoalProgressCommand request, CancellationToken cancellationToken)
    {
        var goalRepository = unitOfWork.Repository<PerformanceGoal>();
        var goal = await goalRepository.GetByIdAsync(request.GoalId, cancellationToken);

        if (goal is null)
            return Result.Failure<Guid>(Error.NotFound("PerformanceGoal.NotFound", $"Performance goal '{request.GoalId}' was not found."));

        if (goal.Status != PerformanceGoalStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("PerformanceGoal.NotActive", "Only an active goal can have progress recorded."));

        var updatedByExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.UpdatedById, cancellationToken);

        if (!updatedByExists)
            return Result.Failure<Guid>(Error.Validation("GoalProgressUpdate.InvalidUpdatedBy", "The specified updater does not exist."));

        var now = dateTimeProvider.UtcNow;

        var progressUpdate = GoalProgressUpdate.Create(request.GoalId, request.ProgressPercent, request.Evidence, request.UpdatedById, now);
        await unitOfWork.Repository<GoalProgressUpdate>().AddAsync(progressUpdate, cancellationToken);

        goal.ApplyProgressUpdate(request.ProgressPercent, request.Evidence);
        goalRepository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(progressUpdate.Id);
    }
}
