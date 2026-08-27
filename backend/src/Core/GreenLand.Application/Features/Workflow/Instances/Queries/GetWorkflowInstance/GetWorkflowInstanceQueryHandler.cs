using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowInstance;

public sealed class GetWorkflowInstanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkflowInstanceQuery, Result<WorkflowInstanceDetailDto>>
{
    public async Task<Result<WorkflowInstanceDetailDto>> Handle(
        GetWorkflowInstanceQuery request, CancellationToken cancellationToken)
    {
        var instance = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.InstanceId, cancellationToken);
        if (instance is null)
            return Result.Failure<WorkflowInstanceDetailDto>(Error.NotFound(
                "WorkflowInstance.NotFound", $"Workflow instance '{request.InstanceId}' was not found."));

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstAsync(d => d.Id == instance.WorkflowDefinitionId, cancellationToken);
        var versionNumber = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => v.Id == instance.WorkflowDefinitionVersionId)
            .Select(v => v.VersionNumber)
            .FirstAsync(cancellationToken);
        var initiatorUsername = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == instance.InitiatorId)
            .Select(u => u.Username)
            .FirstAsync(cancellationToken);

        // Materialized then ordered client-side: SQLite (used by the test fixture) cannot
        // ORDER BY DateTimeOffset columns.
        var steps = await dbContext.PlatformWorkflowStepInstances.AsNoTracking()
            .Where(s => s.WorkflowInstanceId == instance.Id)
            .ToListAsync(cancellationToken);
        var stepDtos = steps
            .OrderBy(s => s.EnteredAt)
            .Select(s => new WorkflowStepInstanceDto(
                s.Id, s.StepKey, s.StepType.ToString(), s.Status.ToString(), s.EnteredAt, s.ExitedAt, s.Notes))
            .ToList();

        var tasks = await dbContext.WorkflowTasks.AsNoTracking()
            .Where(t => t.WorkflowInstanceId == instance.Id)
            .Join(dbContext.AppUsers.AsNoTracking(),
                task => task.AssigneeId,
                user => user.Id,
                (task, user) => new { task, user.Username })
            .ToListAsync(cancellationToken);
        var taskDtos = tasks
            .OrderBy(t => t.task.CreatedAt)
            .Select(t => new WorkflowInstanceTaskDto(
                t.task.Id, t.task.StepKey, t.task.TaskType.ToString(), t.task.Title,
                t.task.Status.ToString(), t.task.Priority.ToString(), t.Username,
                t.task.DueAt, t.task.CompletedAt, t.task.Decision?.ToString(), t.task.CompletionComment))
            .ToList();

        return Result.Success(new WorkflowInstanceDetailDto(
            instance.Id, instance.DefinitionCode, definition.Name, versionNumber,
            instance.SourceModule, instance.SourceEntityType, instance.SourceEntityId, instance.BusinessKey,
            instance.Status.ToString(), instance.CurrentStepKey, instance.ContextJson,
            instance.InitiatorId, initiatorUsername, instance.CorrelationId,
            instance.StartedAt, instance.CompletedAt, instance.TerminalReason,
            stepDtos, taskDtos));
    }
}
