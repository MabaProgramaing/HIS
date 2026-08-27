using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;

public sealed class DecideWorkflowTaskCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    WorkflowEngine engine)
    : IRequestHandler<DecideWorkflowTaskCommand, Result>
{
    public async Task<Result> Handle(DecideWorkflowTaskCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var task = await dbContext.WorkflowTasks
            .FirstOrDefaultAsync(t => t.Id == request.TaskId, cancellationToken);
        if (task is null)
            return Result.Failure(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found."));

        // Visibility is not actability (SWF-TASK-007): only the resolved assignee may decide.
        if (task.AssigneeId != currentUser.UserId)
            return Result.Failure(Error.Forbidden(
                "WorkflowTask.NotAssignee", "This task is not assigned to you."));

        if (!task.IsActionable)
            return Result.Failure(Error.Conflict(
                "WorkflowTask.AlreadyClosed", "This task has already been completed or closed."));

        if (task.TaskType != WorkflowTaskType.Approval)
            return Result.Failure(Error.Conflict(
                "WorkflowTask.NotApproval", "This task is not an approval task; complete it instead."));

        var instance = await dbContext.PlatformWorkflowInstances
            .FirstAsync(i => i.Id == task.WorkflowInstanceId, cancellationToken);
        if (!instance.IsActive)
            return Result.Failure(Error.Conflict(
                "WorkflowInstance.NotActive", "The owning workflow instance has already reached a terminal state."));

        var stepsJson = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => v.Id == instance.WorkflowDefinitionVersionId)
            .Select(v => v.StepsJson)
            .FirstAsync(cancellationToken);

        if (!WorkflowGraphParser.TryParse(stepsJson, out var graph, out var parseErrors))
            return Result.Failure(Error.Conflict(
                "Workflow.CorruptPublishedGraph", string.Join(" ", parseErrors)));

        var result = await engine.ApplyDecisionAsync(
            instance, graph!, task, request.Decision, currentUser.UserId.Value, request.Comment, cancellationToken);
        if (result.IsFailure)
            return result;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
