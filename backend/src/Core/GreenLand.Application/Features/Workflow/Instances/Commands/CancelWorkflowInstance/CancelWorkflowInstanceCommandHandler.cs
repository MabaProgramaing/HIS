using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.CancelWorkflowInstance;

public sealed class CancelWorkflowInstanceCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelWorkflowInstanceCommand, Result>
{
    public async Task<Result> Handle(CancelWorkflowInstanceCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var instance = await dbContext.PlatformWorkflowInstances
            .FirstOrDefaultAsync(i => i.Id == request.InstanceId, cancellationToken);
        if (instance is null)
            return Result.Failure(Error.NotFound(
                "WorkflowInstance.NotFound", $"Workflow instance '{request.InstanceId}' was not found."));

        if (!instance.IsActive)
            return Result.Failure(Error.Conflict(
                "WorkflowInstance.NotActive", "This workflow instance has already reached a terminal state."));

        var now = dateTimeProvider.UtcNow;

        var openTasks = await dbContext.WorkflowTasks
            .Where(t => t.WorkflowInstanceId == instance.Id
                        && (t.Status == WorkflowTaskStatus.Assigned || t.Status == WorkflowTaskStatus.Claimed))
            .ToListAsync(cancellationToken);
        foreach (var task in openTasks)
            task.Cancel(now);

        var openSteps = await dbContext.PlatformWorkflowStepInstances
            .Where(s => s.WorkflowInstanceId == instance.Id && s.Status == WorkflowStepStatus.Active)
            .ToListAsync(cancellationToken);
        foreach (var step in openSteps)
            step.Cancel(now, "Workflow cancelled.");

        var pendingTimers = await dbContext.WorkflowTimers
            .Where(t => t.WorkflowInstanceId == instance.Id
                        && (t.Status == WorkflowTimerStatus.Scheduled || t.Status == WorkflowTimerStatus.Dispatched))
            .ToListAsync(cancellationToken);
        foreach (var timer in pendingTimers)
            timer.Cancel();

        instance.Cancel(now, request.Reason);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowCancelled, instance.CorrelationId, now,
            actorId: currentUser.UserId, details: request.Reason));

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
