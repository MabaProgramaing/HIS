using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowTimeline;

public sealed class GetWorkflowTimelineQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkflowTimelineQuery, Result<IReadOnlyList<WorkflowTimelineEntryDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowTimelineEntryDto>>> Handle(
        GetWorkflowTimelineQuery request, CancellationToken cancellationToken)
    {
        var instanceExists = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.Id == request.InstanceId, cancellationToken);
        if (!instanceExists)
            return Result.Failure<IReadOnlyList<WorkflowTimelineEntryDto>>(Error.NotFound(
                "WorkflowInstance.NotFound", $"Workflow instance '{request.InstanceId}' was not found."));

        // Materialized then ordered client-side: SQLite (used by the test fixture) cannot
        // ORDER BY DateTimeOffset columns.
        var events = await dbContext.WorkflowAuditEvents.AsNoTracking()
            .Where(e => e.WorkflowInstanceId == request.InstanceId)
            .ToListAsync(cancellationToken);

        var actorIds = events.Where(e => e.ActorId is not null).Select(e => e.ActorId!.Value).Distinct().ToList();
        var usernames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        var entries = events
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .Select(e => new WorkflowTimelineEntryDto(
                e.EventType,
                e.StepKey,
                e.TaskId,
                e.ActorId is { } actorId && usernames.TryGetValue(actorId, out var username) ? username : null,
                e.Details,
                e.OccurredAt))
            .ToList();

        return Result.Success<IReadOnlyList<WorkflowTimelineEntryDto>>(entries);
    }
}
