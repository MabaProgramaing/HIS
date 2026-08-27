using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.GetMyWorkflowTask;

public sealed class GetMyWorkflowTaskQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<GetMyWorkflowTaskQuery, Result<WorkflowTaskDto>>
{
    public async Task<Result<WorkflowTaskDto>> Handle(
        GetMyWorkflowTaskQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<WorkflowTaskDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var task = await dbContext.WorkflowTasks.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TaskId, cancellationToken);
        if (task is null || task.AssigneeId != currentUser.UserId)
            return Result.Failure<WorkflowTaskDto>(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found in your inbox."));

        var definitionName = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.Id == task.WorkflowInstanceId)
            .Join(dbContext.PlatformWorkflowDefinitions.AsNoTracking(),
                instance => instance.WorkflowDefinitionId,
                definition => definition.Id,
                (instance, definition) => definition.Name)
            .FirstAsync(cancellationToken);

        return Result.Success(new WorkflowTaskDto(
            task.Id, task.WorkflowInstanceId, definitionName, task.StepKey,
            task.TaskType.ToString(), task.Title, task.Status.ToString(), task.Priority.ToString(),
            task.SourceModule, task.SourceEntityType, task.SourceEntityId,
            task.CreatedAt, task.DueAt, task.CompletedAt,
            task.Decision?.ToString(), task.CompletionComment, task.DeepLink));
    }
}
