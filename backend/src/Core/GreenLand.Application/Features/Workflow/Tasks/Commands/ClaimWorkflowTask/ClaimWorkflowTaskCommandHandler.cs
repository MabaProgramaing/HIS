using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.ClaimWorkflowTask;

public sealed class ClaimWorkflowTaskCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ClaimWorkflowTaskCommand, Result>
{
    public async Task<Result> Handle(ClaimWorkflowTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var task = await dbContext.WorkflowTasks
            .FirstOrDefaultAsync(t => t.Id == request.TaskId, cancellationToken);
        if (task is null)
            return Result.Failure(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found."));

        if (task.AssigneeId != currentUser.UserId)
            return Result.Failure(Error.Forbidden(
                "WorkflowTask.NotAssignee", "This task is not assigned to you."));

        if (task.Status != WorkflowTaskStatus.Assigned)
            return Result.Failure(Error.Conflict(
                "WorkflowTask.NotClaimable", "Only an assigned task can be claimed."));

        task.Claim(currentUser.UserId.Value, dateTimeProvider.UtcNow);

        var correlationId = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.Id == task.WorkflowInstanceId)
            .Select(i => i.CorrelationId)
            .FirstAsync(cancellationToken);
        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            task.WorkflowInstanceId, WorkflowAuditEventTypes.TaskClaimed, correlationId, dateTimeProvider.UtcNow,
            stepKey: task.StepKey, taskId: task.Id, actorId: currentUser.UserId));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
