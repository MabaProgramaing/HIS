using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.AddWorkflowTaskComment;

public sealed class AddWorkflowTaskCommentCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddWorkflowTaskCommentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddWorkflowTaskCommentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var task = await dbContext.WorkflowTasks.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TaskId, cancellationToken);
        if (task is null)
            return Result.Failure<Guid>(Error.NotFound(
                "WorkflowTask.NotFound", $"Task '{request.TaskId}' was not found."));

        var comment = WorkflowTaskComment.Create(
            task.Id, task.WorkflowInstanceId, currentUser.UserId.Value, request.Text);
        await unitOfWork.Repository<WorkflowTaskComment>().AddAsync(comment, cancellationToken);

        var correlationId = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.Id == task.WorkflowInstanceId)
            .Select(i => i.CorrelationId)
            .FirstAsync(cancellationToken);
        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            task.WorkflowInstanceId, WorkflowAuditEventTypes.CommentAdded, correlationId, dateTimeProvider.UtcNow,
            stepKey: task.StepKey, taskId: task.Id, actorId: currentUser.UserId));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(comment.Id);
    }
}
