using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Tasks.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Queries.ListWorkflowTaskComments;

public sealed class ListWorkflowTaskCommentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkflowTaskCommentsQuery, Result<IReadOnlyList<WorkflowTaskCommentDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowTaskCommentDto>>> Handle(
        ListWorkflowTaskCommentsQuery request, CancellationToken cancellationToken)
    {
        var taskExists = await dbContext.WorkflowTasks.AsNoTracking()
            .AnyAsync(t => t.Id == request.TaskId, cancellationToken);
        if (!taskExists)
            return Result.Failure<IReadOnlyList<WorkflowTaskCommentDto>>(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found."));

        // Materialized then ordered client-side: SQLite (used by the test fixture) cannot
        // ORDER BY DateTimeOffset columns.
        var comments = await dbContext.WorkflowTaskComments.AsNoTracking()
            .Where(c => c.WorkflowTaskId == request.TaskId)
            .Join(dbContext.AppUsers.AsNoTracking(),
                comment => comment.AuthorId,
                user => user.Id,
                (comment, user) => new { comment, user.Username })
            .ToListAsync(cancellationToken);

        var dtos = comments
            .OrderBy(c => c.comment.CreatedAt)
            .Select(c => new WorkflowTaskCommentDto(
                c.comment.Id, c.comment.WorkflowTaskId, c.Username, c.comment.Text, c.comment.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<WorkflowTaskCommentDto>>(dtos);
    }
}
