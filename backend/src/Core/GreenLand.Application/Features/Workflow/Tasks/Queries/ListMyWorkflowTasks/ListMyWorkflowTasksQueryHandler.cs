using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.ListMyWorkflowTasks;

public sealed class ListMyWorkflowTasksQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListMyWorkflowTasksQuery, Result<PagedResult<WorkflowTaskDto>>>
{
    public async Task<Result<PagedResult<WorkflowTaskDto>>> Handle(
        ListMyWorkflowTasksQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<PagedResult<WorkflowTaskDto>>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var query = dbContext.WorkflowTasks.AsNoTracking()
            .Where(t => t.AssigneeId == currentUser.UserId);

        if (request.Status is not null)
            query = query.Where(t => t.Status == request.Status);

        if (request.TaskType is not null)
            query = query.Where(t => t.TaskType == request.TaskType);

        if (request.OverdueOnly)
        {
            var now = dateTimeProvider.UtcNow;
            query = query.Where(t => t.DueAt != null && t.DueAt < now);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Guid v7 ids are time-ordered — newest first, translatable on SQLite.
        var page = await query
            .OrderByDescending(t => t.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Join(dbContext.PlatformWorkflowInstances.AsNoTracking(),
                task => task.WorkflowInstanceId,
                instance => instance.Id,
                (task, instance) => new { task, instance.WorkflowDefinitionId })
            .Join(dbContext.PlatformWorkflowDefinitions.AsNoTracking(),
                x => x.WorkflowDefinitionId,
                definition => definition.Id,
                (x, definition) => new { x.task, definition.Name })
            .ToListAsync(cancellationToken);

        var items = page.Select(x => new WorkflowTaskDto(
            x.task.Id, x.task.WorkflowInstanceId, x.Name, x.task.StepKey,
            x.task.TaskType.ToString(), x.task.Title, x.task.Status.ToString(), x.task.Priority.ToString(),
            x.task.SourceModule, x.task.SourceEntityType, x.task.SourceEntityId,
            x.task.CreatedAt, x.task.DueAt, x.task.CompletedAt,
            x.task.Decision?.ToString(), x.task.CompletionComment, x.task.DeepLink)).ToList();

        return Result.Success(new PagedResult<WorkflowTaskDto>(
            items, totalCount, request.PageNumber, request.PageSize));
    }
}
