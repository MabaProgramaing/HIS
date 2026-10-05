using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.ReassignWorkflowTask;

public sealed class ReassignWorkflowTaskCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReassignWorkflowTaskCommand, Result>
{
    public async Task<Result> Handle(ReassignWorkflowTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var task = await dbContext.WorkflowTasks
            .FirstOrDefaultAsync(t => t.Id == request.TaskId, cancellationToken);
        if (task is null)
            return Result.Failure(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found."));

        if (!task.IsActionable)
            return Result.Failure(Error.Conflict(
                "WorkflowTask.AlreadyClosed", "This task has already been completed or closed."));

        var newAssigneeActive = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.NewAssigneeId && u.IsActive, cancellationToken);
        if (!newAssigneeActive)
            return Result.Failure(Error.Conflict(
                "WorkflowTask.AssigneeInactive", "The new assignee is not an active user."));

        var instance = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .FirstAsync(i => i.Id == task.WorkflowInstanceId, cancellationToken);

        // A reassignment must not hand the requester their own approval (SWF-SOD-003); the
        // decision-time guard in the engine backs this up.
        if (request.NewAssigneeId == instance.InitiatorId)
            return Result.Failure(Error.Conflict(
                "Workflow.SodViolation", "A task cannot be reassigned to the workflow's requester."));

        var previousAssignee = task.AssigneeId;
        task.Reassign(request.NewAssigneeId);

        var now = dateTimeProvider.UtcNow;
        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            task.WorkflowInstanceId, WorkflowAuditEventTypes.TaskReassigned, instance.CorrelationId, now,
            stepKey: task.StepKey, taskId: task.Id, actorId: currentUser.UserId,
            details: $"from={previousAssignee}; to={request.NewAssigneeId}; reason={request.Reason}"));

        await new Engine.WorkflowNotifier(dbContext).NotifyAsync(
            request.NewAssigneeId,
            "Task reassigned to you",
            task.Title,
            Engine.WorkflowNotificationCategories.TaskAssigned,
            task.WorkflowInstanceId,
            task.Id,
            task.DeepLink,
            cancellationToken,
            new GreenLand.Domain.Entities.Workflow.NotificationKeys("taskReassigned"));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
